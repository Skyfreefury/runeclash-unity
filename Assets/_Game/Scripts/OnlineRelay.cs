using System.Threading.Tasks;
using Unity.Netcode.Transports.UTP;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Relay;
using Unity.Services.Relay.Models;

/// Salas por internet con Unity Relay (proyecto Runeclash en Unity Cloud).
/// El anfitrión pide una plaza en un servidor de Unity y recibe un código de 6 caracteres;
/// los demás lo escriben y el tráfico pasa por ese servidor, sin IP ni puertos abiertos.
/// La partida sigue corriendo en el PC del anfitrión.
public static class OnlineRelay
{
    static Task ready;

    /// Inicia los servicios y entra como jugador anónimo, una vez por ejecución.
    /// Cada ejecución usa un perfil propio para que 2 copias del juego en el mismo PC sean jugadores distintos.
    static Task Ready() => ready ??= Init();

    static async Task Init()
    {
        var options = new InitializationOptions();
        options.SetProfile("p" + UnityEngine.Random.Range(0, int.MaxValue).ToString("x"));
        await UnityServices.InitializeAsync(options);
        if (!AuthenticationService.Instance.IsSignedIn) await AuthenticationService.Instance.SignInAnonymouslyAsync();
    }

    /// Reserva la sala para "maxClients" jugadores además del anfitrión y devuelve el código.
    public static async Task<string> Host(UnityTransport transport, int maxClients)
    {
        try { await Ready(); } catch { ready = null; throw; }
        Allocation a = await RelayService.Instance.CreateAllocationAsync(maxClients);
        transport.SetRelayServerData(AllocationUtils.ToRelayServerData(a, "dtls"));
        return await RelayService.Instance.GetJoinCodeAsync(a.AllocationId);
    }

    public static async Task Join(UnityTransport transport, string code)
    {
        try { await Ready(); } catch { ready = null; throw; }
        JoinAllocation a = await RelayService.Instance.JoinAllocationAsync(code.Trim().ToUpperInvariant());
        transport.SetRelayServerData(AllocationUtils.ToRelayServerData(a, "dtls"));
    }
}

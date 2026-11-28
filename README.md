# Runeclash (versión Unity)

Juego de acción en arena, pixel art con vista desde arriba. De 2 a 10 jugadores en red, todos contra todos o por equipos de 2v2 a 5v5, con bots. Unity 6000.3.29f1 (6.3 LTS), URP 2D y Netcode for GameObjects 2.14.

Documentación (requisitos, clases, arte): repositorio [runeclash](https://github.com/Skyfreefury/runeclash), carpeta `docs/`.

## Estado
Fases F0 a F6 hechas: combate, 2 clases (Caballero y Mago) con armas que se desbloquean, bots, runas, forja de legendarias, partida con podio, red por IP con sala de espera y modos por equipos con el mapa Fortaleza partida. El arte es provisional, generado por código.

## Controles
WASD mover, ratón apuntar, clic izquierdo atacar, clic derecho o Espacio habilidad, Q o rueda cambiar arma, B forja, Tab tabla, F11 pantalla completa.

## Cómo se genera y se prueba
- `Assets/Editor/PrototypeSetup.cs` (menú Runeclash > Generar prototipo) crea arte, datos, prefabs, mapas y la escena `Assets/_Game/Scenes/Main.unity`.
- `Assets/Editor/BuildTools.cs` (menú Runeclash > Build Windows) exporta a `Builds/Windows/Runeclash.exe`.
- `Tools/run_autotest.ps1`: genera, compila y lanza una partida contra bots.
- `Tools/run_nettest.ps1 -Mode 0..4`: lanza anfitrión y cliente en el mismo PC y compara la tabla final de los dos.
- Todo PNG dentro de `Assets/_Game/Art` se importa como pixel art (16 px por unidad, sin filtro).

## Red
Puerto UDP 7778. El anfitrión puede necesitar abrirlo en su router para partidas por internet.

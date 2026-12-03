# RustDream engine packages

TGS can install an operator-supplied RustDream build as a custom engine ZIP.
Use engine type `RustDream`, the runtime's full 40-digit Git commit SHA as
`sourceSHA`, and `uploadCustomZip: true` in the engine installation request.
The uploading account needs the `InstallCustomOrChangeActiveRustDreamVersion`
instance right. TGS assigns an iteration number to the installed package.

Put the platform's binaries in `bin/` at the archive root.

| Platform | RustDream executable | BYOND Dream Maker and its private libraries |
|---|---|---|
| Windows | `bin/byond-dmb.exe` | `bin/dm.exe` and the matching BYOND DLLs, including `bin/byondcore.dll` |
| Linux | `bin/byond-dmb` | `bin/DreamMaker` and the matching BYOND shared libraries, including `bin/libbyond.so` |

Use Dream Maker 516 to produce the world's `.dmb`. Keep the BYOND files
private to the installation. TGS sets the Linux executable permissions and
generates a compiler wrapper that loads its adjacent libraries. The standard
optional `compiler.env` and `server.env` files can be placed at the archive
root. The host must provide any system libraries the packaged binaries need,
including the Dream Maker architecture's loader.

To opt into a running RustDream DreamDaemon certification oracle, set
`RUSTDREAM_DD_AUTH=127.0.0.1:27101` in `server.env` and adjust the port to
match the private listener. The oracle runs separately from TGS's game
process.

TGS builds the game with `-DRUSTDREAM` and runs it with `--auto`, the configured
TCP port and security flag, and URL-encoded `world.params`. Games embedding
DMAPI should use the version in this branch to report RustDream from
`world.TgsEngine()`. The normal TGS DMAPI deployment checks still apply.

Automatic engine downloads, Hub publishing, webclient serving and graceful
process shutdown are outside this initial integration. TGS captures process
output and uses its normal forced-stop path. Completing a TGS-managed game
deployment also requires a RustDream build that supports the DMAPI callbacks
used by that game.

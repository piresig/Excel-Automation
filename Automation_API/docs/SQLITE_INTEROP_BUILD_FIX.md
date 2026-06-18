# SQLite.Interop build/runtime fix

This patch fixes the native SQLite interop deployment used by System.Data.SQLite.

Changes:

- Removed the direct `<None Include=...SQLite.Interop.dll>` item that Visual Studio can reject because it links a file already under the project tree.
- Added the official NuGet targets import for `Stub.System.Data.SQLite.Core.NetFramework`, which copies both x86/x64 `SQLite.Interop.dll` files to the output folder during build.

Expected output after build:

- `bin/<Configuration>/x64/SQLite.Interop.dll`
- `bin/<Configuration>/x86/SQLite.Interop.dll`

Run Clean + Build after applying.

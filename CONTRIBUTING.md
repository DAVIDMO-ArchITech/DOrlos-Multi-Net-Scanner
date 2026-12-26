# Contributing

Thanks for helping. D.Orlo's Multi-Net Scanner is a one-person project, so bug reports, device reports and small, focused pull requests are the most useful help.

## Where things go

- **A device shows the wrong maker, model, type or port name?** That knowledge lives in **[D.Orlo's Network Engine](https://github.com/DAVIDMO-ArchITech/DOrlos-Network-Engine)**. [Open a device data report there](https://github.com/DAVIDMO-ArchITech/DOrlos-Network-Engine/issues/new?template=device_data.yml), and both apps get the fix.
- **The app does something wrong** (a crash, a wrong filter, a broken export)? [Open a bug report](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/issues/new?template=bug_report.yml) here.
- **An idea?** Post it in [Discussions → Ideas](https://github.com/DAVIDMO-ArchITech/DOrlos-Multi-Net-Scanner/discussions/categories/ideas).

**The engine holds the knowledge; this app decides how to use it.** Lists of ports, makers and device rules belong in the engine, not hard-coded here.

## Code changes

1. Fork, then branch from `main`. Clone the engine next to this repo (see [Building from source](README.md#building-from-source)).
2. Build with the [.NET 11 SDK](https://dotnet.microsoft.com/download):
   ```powershell
   dotnet build src/App
   dotnet run --project src/App
   ```
3. Try your change on **Help → Open the demo office network**, so no real network data is needed.
4. Add a `CHANGELOG.md` entry. Fixes after 2.0.0 go up one patch number each (2.0.47, 2.0.48, …).
5. Open a pull request. The template has a short checklist.

## Rules

- **Read-only on the network.** SNMP gets and walks, never sets. Probes only ask. Anything that changes a device (restart, shutdown) is a separate, explicit action the user clicks.
- **Nothing leaves the PC** unless the user presses a button that says so.
- **No real scan data** in screenshots, tests or issues. Use the demo network (10.20.0.0/24, `example.lan`).
- Plain, short comments that say why.

By taking part you agree to the [code of conduct](CODE_OF_CONDUCT.md).

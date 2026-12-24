# SMTx

A live map and intel companion for [EVE Online](https://www.eveonline.com), for Windows, macOS and Linux. It is a rebuild of [SMT](https://github.com/Slazanger/SMT), Slazanger's Eve Map Tool.

It shows where your characters are, warns you when somebody reports hostiles nearby, and plans routes, jumps and wormhole connections. It reads EVE's own log files and public services, and works in eight languages.

- [Installing it](release-site/README.md), with the known limits of the beta and how to report a problem
- [What it can do](docs/feature-parity.md), compared with SMT
- [How it is built](docs/PLAN.md), and [how a release is made](docs/releasing.md)

To build it, install the .NET SDK in [global.json](global.json) and run `dotnet run --project src/SMTx.Desktop`.

## Licence

[MIT](LICENSE). The licences of the libraries inside are in [licences](licences), in every package, and in the app under "About and licences".

© 2014 CCP hf. All rights reserved. "EVE", "EVE Online", "CCP", and all related logos and images are trademarks or registered trademarks of CCP hf. CCP does not endorse this app and is not affiliated with it.

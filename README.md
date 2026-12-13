<p align="center">
  <img src="docs/img/icon-controller.png" width="88" alt="Agent-bridge controller">
  <img src="docs/img/icon-host.png" width="88" alt="Agent-bridge host">
</p>

<h1 align="center">Agent-bridge</h1>

<p align="center">
  Remote support for company Windows PCs over a private network, with the employee's consent.<br>
  No relay server, no open ports, no router setup.
</p>

<p align="center">
  <a href="https://wateenmwm.github.io/Agent-Bridge/"><b>Full installation guide</b></a>
</p>

![Controller](docs/img/controller-devices.png)

## What it is

Two Windows apps built on [Tailscale](https://tailscale.com) and [RustDesk](https://rustdesk.com):

| App | Runs on | Role |
|---|---|---|
| **Controller** · `AgentBridge.exe` | The IT administrator's computer | Lists the PCs, connects with one click, generates verification codes, builds install packages, publishes signed updates |
| **Host** · `AgentBridgeHost.exe` | Every company PC | Installs Tailscale and RustDesk as services, enforces the access method the employee agreed to, shows when IT is connected |

## Highlights

- **Two access methods.** *Approval with a verification code*: the employee types a one-time code from IT for each session. *Unattended access*: for shared or unattended PCs, which stay awake while it is active.
- **Employee in control.** The employee sees every session, can end it at any time and can make access stricter. Enabling unattended access requires an IT code.
- **Private network only.** A Tailscale policy lets your devices reach PCs on the RustDesk port only, and PCs reach the controller on the update port only.
- **Signed automatic updates.** PCs install new host versions only after checking an RSA-3072 signature, never during a session.
- **Phone access.** Authorize your phone from the controller and connect with RustDesk mobile.
- **Windows 7 support** through a dedicated package.
- **English and Arabic**, dark and light themes.

## Quick start

```powershell
git clone https://github.com/wateenmwm/Agent-Bridge
cd Agent-Bridge
powershell -ExecutionPolicy Bypass -File tools\make-icons.ps1
powershell -ExecutionPolicy Bypass -File tools\fetch-installers.ps1
powershell -ExecutionPolicy Bypass -File build.ps1
```

The build uses the C# compiler that ships with Windows (.NET Framework 4.8), no SDK required. The apps land in `dist\`.

Then follow the [installation guide](https://wateenmwm.github.io/Agent-Bridge/): Tailscale policy and auth key, controller setup, install package, installation on each PC.

<p align="center">
  <img src="docs/img/host-install.png" width="360" alt="Host setup">
  &nbsp;
  <img src="docs/img/host-code.png" width="345" alt="Host window">
</p>

## Security notes

- Install packages contain your Tailscale auth key and the organization secret. Share them privately, one person at a time.
- Your company settings are stored on the administrator computer, encrypted with Windows DPAPI. Nothing about your organization is part of this repository.
- See the [security model](https://wateenmwm.github.io/Agent-Bridge/#security) for details.

## License

[MIT](LICENSE). IBM Plex Sans Arabic and Noto Kufi Arabic are included under the SIL Open Font License, see `assets/fonts`. Agent-bridge is not affiliated with Tailscale or RustDesk.

<p align="center"><sub>Made by <b>MWM</b></sub></p>

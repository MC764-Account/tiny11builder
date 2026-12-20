# Tiny11 Builder

**Build a smaller Windows 11 installer. Choose what stays.**

Start with an official Microsoft image or your own ISO, choose the apps and
features you want, and create your installer in a native Windows app.
Your original source media is left unchanged.

[**Download for Windows**](https://github.com/ntdevlabs/tiny11builder/releases/latest) ·
[What's new in 0.2.0](docs/release-notes-0.2.0.md) ·
[Watch the 0.2.0 demo](https://youtu.be/Ijp3J8SYqLc) ·
[Get help or report a problem](https://github.com/ntdevlabs/tiny11builder/issues)

![Tiny11 Builder: choose Tiny11, Tiny11 Core or Custom from the welcome screen](docs/images/ui-welcome.png)

## Get started

1. **Download and extract the whole ZIP.** Choose **x64** for Intel/AMD PCs or
   **ARM64** for Windows on ARM.
2. **Open `Tiny11Builder.exe`.** Approve the administrator prompt.
3. **Choose your Windows image and what to keep.** Download an official image
   in the app or select your own, review your choices, then build your ISO.

The app includes its .NET runtime. For image-tool requirements and a full
walkthrough, see the [usage guide](docs/usage.md).

## Pick a starting point

| Choose | When it fits |
| --- | --- |
| **Tiny11** | A leaner image that also turns off updates, telemetry, suggestions and taskbar extras by policy. Update services, Defender and recovery are kept, so the policies can be reverted. |
| **Custom** | Choose removals yourself, or load a recipe and adjust it to your needs. |
| **Tiny11 Core** | Disposable test VMs. Removes update and recovery support and disables Windows Update. Defender is left alone unless you select it. |

> **Try your image in a virtual machine first.** Core cannot be updated or
> serviced. Advanced Custom removals can break Windows, apps or devices.

## More control in 0.2.0

- **Reuse a setup you like.** Load a recipe, review its selected removals,
  and adapt it to another Windows image.
- **Know what will change.** Browse the Tiny11 and Core removal plans, or
  export a complete list of components for a closer look.
- **Bring updates along.** Add local Windows update packages before building,
  in the order your image needs.
- **Use your language.** English and Simplified Chinese are included.
  Additional languages can use [translation files](docs/translation.md).
- **Harden by policy.** Clean taskbar, recent items and suggestions off,
  privacy lockdown and policy-based update groups ship in both presets.
  Defender and Windows Security sits first in the component list, is never
  preselected, and owns every Defender change: it removes the client package
  the way `tiny11Coremaker.ps1` does, and the Core removals switch never touches
  Defender. It matches every Defender package name Windows 11 has shipped and logs
  what the image actually contains; two Custom-only groups extend it to the
  group-policy, Application Guard and Sense packages and to deleting the engine
  payload itself.
- **Go further with Custom.** Fine-tune individual removals — including
  Defender and Windows Security — and create a smaller installer from your own
  Windows image.

Turbo mode speeds up processing. Interrupted builds can resume once a saved
image checkpoint is available.

[Read the full 0.2.0 release notes](docs/release-notes-0.2.0.md)

## Watch what's new

[![Watch the Tiny11 Builder 0.2.0 showcase on YouTube](docs/images/video-0.2.0.jpg)](https://youtu.be/Ijp3J8SYqLc)

## A look inside

| See what a preset removes | Check your build before starting |
| --- | --- |
| ![Tiny11 preset details and its removal plan](docs/images/ui-presets.png) | ![Review of the selected Windows image, output and build options](docs/images/ui-review.png) |

## Compatibility and advanced use

Windows 11 images from **22H2 onward** are supported. Insider and Canary builds
need compatible Microsoft image tools; Windows Server is not supported.
See [requirements and compatibility](docs/usage.md) before choosing a source.

<details>
<summary>Looking for deeper customization or a very small image?</summary>

Custom includes individual app, component, service, file, driver and font
removals, plus optional installer cleanup.

The bundled [extreme recipe](recipes/cd700-custom.json) is a starting point
for experimenting with much smaller images, not another build mode.
CD size is an optional target, not a guarantee for every Windows image.
Test the result in an isolated virtual machine.

See the [usage guide](docs/usage.md) for the controls and their tradeoffs.

</details>

## Help keep the next update coming

Tiny11 Builder grows through testing and feedback from people using it.
If it saves you time, a contribution helps fund development, testing across
Windows releases, and fixes for real-world problems.

**[Sponsor monthly](https://github.com/sponsors/ntdevlabs)** ·
**[Send a one-time thanks](https://ko-fi.com/ntdev)**

You can also use [Patreon](https://www.patreon.com/ntdev) or
[PayPal](https://paypal.me/ntdev2).

**Every feature is free, whether you donate or not.** Clear bug reports,
testing in a VM, and sharing the [demo](https://youtu.be/Ijp3J8SYqLc) help too.

---

[Usage and build instructions](docs/usage.md) ·
[Translation guide](docs/translation.md) ·
[Attribution and distribution notices](NOTICE.md)

The original PowerShell builders remain in this repository.

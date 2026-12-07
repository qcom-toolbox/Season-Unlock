# Security

## Reporting a problem

If you find a security problem in Season Unlock, please report it privately rather than in a public issue: use **Security › Report a vulnerability** on this repository, or contact the repository owner through GitHub.

Please include:

- what the problem is and what someone could do with it
- the steps to reproduce it
- your Windows version and the Season Unlock version (shown in the exe's file properties)

You'll get a reply as soon as possible. This is a hobby project with no bug bounty and no guaranteed response time.

## What Season Unlock can and can't do

- It runs with **your normal user rights**. It never asks for admin rights and never uses them.
- It changes things **only for your user**: one scheduled task, its own settings file, optional shortcuts, and one installed-apps entry under `HKEY_CURRENT_USER`.
- It **never connects to the network** or downloads anything. The only programs it starts are itself (the **Preview** button runs a second copy to play the effect) and, after uninstalling from Windows Settings, File Explorer at the program folder.
- The overlay window is click-through and never takes keyboard focus, so it can't capture your input.

## Antivirus warnings

Release builds are not code-signed. Because Season Unlock sets up a task that runs when you unlock Windows, antivirus software can occasionally flag a new build. Only run builds you compiled yourself from this source with `build.ps1`, or got from this repository.

---
title: Working together
order: 125
summary: Share the open project and work in it live with others, from Lapin or from a browser.
---

<!-- video sharing -->

Several people can work in the same project at the same time, as players join a game's server. One of you shares the project from Lapin on their computer: they are the **host**. The others join as **guests**, from Lapin on their own computer or from a browser, with the link the host sends them.

The project stays on the host's computer, and the host's Lapin decides every edit. Guests see the model as it changes, draw with the same tools, and see where the others are.

## Share the project

**File → Collaborate → Share session…**, give your name, choose how guests join, then press **Share**:

- **editors** model as you do;
- **viewers** look and move around, and change nothing.

Lapin shows a **link** and a **code**. Send the link to whoever joins from a browser, and the code to whoever joins from Lapin. Anyone who has them can join until you press **Stop sharing**. Each time you share, the link and the code are new.

![Sharing: the link, the code and who is in the session](shots/share-dialog.webp)

In the same dialog you can make a guest an editor or a viewer, or **ask them to leave**. Close it, and the session goes on. The people icon next to the participants in the top bar opens it again.

While the project is shared and has a file, Lapin saves it every 5 minutes. Only the host saves; guests can export IFC and 3D files for themselves.

## Join a session

- **From a browser**: open the link, give your name and press **Join**. Nothing to install.
- **From Lapin**: on the start screen, or in **File → Collaborate**, choose **Join session…**, paste the link or the code and give your name.

![Joining from Lapin](shots/join-dialog.webp)

A bar at the bottom says whose session you are in. **Leave** takes you back to your own Lapin. If the host stops sharing or closes Lapin, Lapin tells you, and you go back with **Back to Lapin**.

## On a local network

People in the same office, or on the same home network, can work together without the internet: the host's Lapin takes the guests in itself.

**File → Collaborate → Share session…**, choose **On this local network**, give your name and press **Share**. The port is 47830 unless you change it; when another program has it, Lapin takes the next free one.

![Sharing on this local network](shots/share-lan-choice.webp)

Lapin shows this computer's **address** and **port** (for example `192.168.0.31:47830`), the **code**, and an **invitation** that holds the address and the code in one. If the computer is on several networks (Wi-Fi and cable), choose the address of the one the others are on.

![The address, the port and the code](shots/share-lan-dialog.webp)

The others open Lapin on a computer on the same network: **File → Collaborate → Join session…** (or Join session… on the start screen), type the code under **Link or code** and the address under **Host's address**, or paste the invitation alone, give their name and press **Join**.

![Joining with the host's address and the code](shots/join-lan-dialog.webp)

- Everything else is as through the relay: editors and viewers, each undoes their own edits, a guest cannot reach the host's files, and the frames are **encrypted end to end** with the invitation's key. That is why they travel as they are over the local network: anyone listening on it reads nothing.
- Lapin opens the port only while you share, and closes it when you press **Stop sharing**.
- **macOS** asks the first time whether Lapin (its engine, *Lapin.Host*) may accept incoming connections: press **Allow**. It may also ask whether Lapin may find devices on your local network: allow that too (on the guests' computers as well). Changed your mind: System Settings → Network → Firewall → Options, and System Settings → Privacy & Security → Local Network.
- **Windows** asks the same through Windows Defender Firewall: tick **Private networks** and press **Allow access**. If no one can join, check that the network is set as private, not public.
- Guests join from the Lapin desktop app. A browser on Lapin's website cannot reach an address on a local network (a secure page may not open a plain connection), so a browser guest needs a relay.

## Between offices

Through the internet, the host and the guests meet at a relay.

- **Lapin's relay** is the default: nothing to set.
- **Your own relay**: a firm can run Lapin's relay program (*Lapin.Relay*, in Lapin's source) on a server of its own that both offices reach, behind HTTPS, and set its address in **File → Preferences… → Sharing → Your own relay** (for example `wss://relay.firm.ro/relay`). Every Share session… through a relay then goes through it; the guests need nothing set, the invitation names it. Leave the field empty to go back to Lapin's. (The `LAPIN_RELAY` environment variable, if set, is used only when the field is empty.)
- When the relay cannot be reached, Share session… says so and offers **On this local network** and **Your own relay…**.

![Preferences → Libraries and sharing](shots/prefs-sharing.webp)

A project file on a shared folder (a NAS, a network drive) opened by two people at once is **not** working together: each Lapin keeps its own copy in memory, and the last to save overwrites the other's work. Share the session instead: one opens the file and shares it, the others join.

## Who is where

The participants are in the top bar, each with their colour. Click one to go to the view they are looking at.

![The participants](shots/participants.webp)

In plan you see the others' cursors with their names, and what they have selected, outlined in their colour.

![A guest's cursor and selection in the host's plan](shots/sharing-plan.webp)

## Undo is your own

<kbd>Ctrl Z</kbd> undoes your last edit, not someone else's. If someone changed it after you, Lapin leaves it as it is and tells you who did. Then your undo goes no further back than that edit.

## Safe by design

- Everything between the host and the guests goes through the relay (Lapin's, your own, or the host's own on a local network), **encrypted end to end** with the invitation's key. The relay passes it on and cannot read it.
- A guest cannot open, save or read files on the host's computer, nor open another project there.
- Lapin opens nothing to the network until you share, and stops when you stop.

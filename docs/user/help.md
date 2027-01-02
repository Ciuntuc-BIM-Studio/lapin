---
title: Help and feedback
order: 130
summary: Ask Me, the questions it answers, reporting a problem, the language and updates.
---

## Ask Me

Click **Ask Me**, the rabbit at the top right, or press <kbd>F1</kbd> anywhere. Type your question in your own words, in the interface's language; the suggested questions, the answers and the buttons are in that language too. Ten of the most asked subjects (units, copying and moving, importing a DWG or PDF, roof gables, levels, printing to PDF, walls, stairs, saving, sections) are written in all 20 languages; the others are answered in English (and Romanian) for now, and you can ask them in any language. A question that matches nothing well gets no answer rather than a wrong one, and offers to send it to us or ask on the forum. Ask Me answers from the questions users have asked before, and a button takes you straight to the right place in the app.

![Ask Me answering how to copy a wall](shots/ask-me.webp)

If Ask Me has no answer, **Send the question** sends it to us. We answer it, and the answer is added to Ask Me for everyone. **Ask on the forum** asks Lapin's users and fans instead: it opens a new topic on the forum with your question as its title.

## The top bar menus

The menus at the start of the tabs' row hold **File**, **Edit** (undo and redo, selecting and finding, delete, Preferences), **Project** (project information and settings, levels, location, standards, materials, profiles, links, versions, phases, check, Save as template…) and **Tools** (Commands…, the Script and Graphs panels, My tools, Quick tools, Extensions…, Interface…, Keyboard shortcuts…). They are made of commands that already exist, and show their keys: [The Edit, Project and Tools menus](interface.md#the-edit-project-and-tools-menus) lists them.

## The help menu

The **?** button next to Ask Me opens the help menu:

![The help menu](shots/help-menu.webp)

- **Ask Lapin…** opens Ask Me.
- **User guide** opens this guide, in the interface's language.
- **Keyboard shortcuts…** opens the list of every command the keyboard can reach, with the keys you have set (see [The interface and shortcuts](interface.md)). It is also under **Tools** in the top bar.
- **Report an issue…** tells us what went wrong, or sends an idea or a question. Say what happened and what you expected, and add a screenshot if it helps. The app's version, its last error messages and what draws Lapin on your computer (the graphics card and its driver, the screen's scale, and in the desktop app the system and its web view) go with the report.
- **Messages…** shows the replies to your reports. It appears once you have asked for a reply.
- **Forum** opens Lapin's forum (forum.lapinbim.com), where users and fans talk, show their work and help each other. The forum is in English, but you can write in your own language.
- **Ask on the forum…** opens a new topic on the forum, in Lapin's category, with the app's version filled in below your text. Nothing else about your computer or your project goes with it. You sign in on the forum and post the topic there.
- **Community (Skool)** is where the courses and the team's other material are.
- **Connect an AI agent…** (desktop app only) gives the commands that connect Claude Code, Claude Desktop, Gemini CLI or another MCP client to the open Lapin: see [Connect an AI agent](mcp.md).
- **Check for updates…** is in the desktop app only.
- **Troubleshoot** is the way back when Lapin misbehaves after a setting or an extension:
  - **Restart in safe mode** starts Lapin again with no extensions (in the desktop app the engine loads none either) and with Lapin's default workspace and preferences. Your own settings are not touched: they come back at the next normal start. A band at the bottom of the window says safe mode is on, with **Restart normally** and **Reset preferences…**.
  - **Reset preferences…** puts the preferences and the workspace (panels, ribbon and bars, shortcuts, display, the tools' remembered options) back to Lapin's defaults and starts Lapin again. Your libraries (title blocks, symbols, patterns, documents, price lists, My tools), the recent projects, the language, the extensions and your accounts are kept.

  When Lapin cannot get as far as the menu: after two starts in a row that did not finish, the next one is in safe mode by itself. In the web version, add `?safe=1` to the address; the desktop app also starts in safe mode with `--safe` on its command line or `LAPIN_SAFE=1` in its environment.

  If the 3D view says that the graphics context is not available, the computer or the web view has run out of graphics contexts (too many 3D windows and previews open) or the graphics driver reset. Lapin tries twice, and when a context is lost while you work it rebuilds the view by itself, with the camera where you left it. Close other 3D windows and previews and press **Try again**; if it keeps happening, restart Lapin.
- **About Lapin…** shows the version, the licence, a link to the source code, and what helpware means. Under **Graphics and system** it shows what draws Lapin on this computer: the graphics card and its driver, whether the drawing is done in software (by the processor, with no graphics card: much slower), the screen's scale and, in the desktop app, the system and the web view the window draws in. On Linux it adds the session (Wayland or X11), the desktop, the WebKitGTK switches that are set and the display cards as the system lists them (maker, model, driver, and which one started the screen). WebKitGTK does not tell web pages the graphics card's name: it answers *Apple GPU* on every computer, so Lapin marks that name as the web view's stand-in, and the display cards line is the one to trust. It also shows what the engine holds in memory (its heap and what the system gave it, the elements it has built) and, with a 3D view open, how many elements it draws merged (and how many of those as copies of one shape, such as the pieces of a furniture type or the doors and windows of a type, and how many copies are too few to be drawn together), how many alone and why, and how long a frame takes: what a report about a slow or heavy project needs. **Copy** copies all of it as text. Paste it into your report or forum post when Lapin is slow or draws wrongly, especially on Linux: it often shows the cause at once.

  ![About Lapin](shots/about.webp)
- **English · Română · Español · Deutsch · Français · Dansk · Italiano · Polski · Português (Brasil) · Português (Portugal) · ພາສາລາວ · 简体中文 · Ελληνικά · Svenska · ไทย · Русский · Українська · Lietuvių · 日本語 · עברית · Tiếng Việt** chooses the interface's language. Your choice is remembered on this computer. This guide is in the first nine (in Lao, Chinese, Greek, Swedish, Thai, Russian, Ukrainian, Lithuanian, Japanese, Hebrew and Vietnamese it opens in English), and **User guide** opens it in the one you chose; the menu at the top of each page of the guide switches it to another.

## Replies to your reports

A report is anonymous unless you ask for an answer. To get one, tick **I'd like a reply** in the report form. You can add a **Nickname (optional)** so we know how to greet you.

![The report form with a reply asked for](shots/report-reply.webp)

- **What is kept.** We keep your nickname and the report. We never need your name, your e-mail address or an account. Like every report, it carries the app's version and its last errors. The server also keeps a scrambled (hashed) form of your network address, only to limit how many reports come from one place. Replies show only in Lapin, never by e-mail. A conversation is kept for 12 months after its last message, then the nickname is removed from it.
- **No account.** The first time you ask for a reply, the app makes a private key and keeps it on this computer. Only the key's fingerprint goes with the report, never the key. The desktop app and the browser each have their own key.
- **Reading replies.** When a reply arrives, a number appears on the **?** button and a notice tells you. **? → Messages…** lists your reports, each with its conversation. Write your answer below a conversation and click **Send**. Answering a closed report opens it again. While replies are on, the app checks for new ones when it starts and every 15 minutes.
- **Settings**, at the bottom of Messages:
  - **Nickname**: change the name shown on your reports.
  - **Stop replies**: the app stops checking. Your key is kept, so **Start replies again** brings them back.
  - **Forget me…**: removes your nickname and your key from all your reports on our server, and deletes the key from this computer. The reports and their messages stay, with no name attached, and you can no longer read or answer them.
  - **Use on another device**: **Show my code** shows your key as a code to copy. On the other computer, paste it under **A code from another device** and click **Use this code**. Whoever has the code can read and answer your messages, so keep it like a password.

## Updates

The desktop app looks for a newer version when it starts, and asks before it installs one. You can also check with **? → Check for updates…**. The web version is always the latest.

# Director

Talk to one Director. It decides who to hire, runs all the Claude and ChatGPT agents at once, checks their work, and puts your game together. Any engine, any genre, new or existing projects.

## Start

1. Unzip the folder anywhere, for example `A:\Director`.
2. Double-click **Start Director.bat**. Windows may warn you because the file was downloaded: choose More info, then Run anyway.
3. If a CLI shows **Sign in**, click it and finish in the terminal window that opens.

You need Node.js 22 or newer (the start file offers to install it), [Git](https://git-scm.com), and at least one of the Claude CLI and the ChatGPT CLI (codex). On macOS or Linux run `./start.sh`.

There is no terminal to keep open. You can close the window while the crew works; everyone keeps going, and starting Director again brings it back. To stop everything, choose Quit Director in the menu under the game's name. If the window is closed and nobody is working, Director closes itself after 10 minutes.

## Good to know

- **Your plans pay, not API keys.** Agents use the subscriptions your CLIs are signed in to. When one hits its limit, its agents wait and go on by themselves.
- **Every agent works in its own copy** of the game, next to your project in a folder ending in `.crew`. Nothing enters your game until the Director has looked at it and the combined game has passed the project's check command ("Tests the game" in Settings). When several people finish at the same time, their work is tested together once and goes in together; if the test fails, Director finds out whose work breaks it and takes in the rest. Each step is a git commit, and History can undo it.
- **GitHub:** projects that already have a GitHub address are updated after every change. Turn this off, or connect a new repository, in Settings.
- **The cloud:** Claude agents can work on Anthropic's computers instead of yours. Set it up once per game under Settings, Agents in the cloud. The game must be on GitHub; unfinished work travels on branches that start with `crew/`. Playing, merging, the check before merging, pictures, outside tools and ChatGPT agents stay on this computer. Pausing or closing Director doesn't stop someone in the cloud: they finish their job, and Director collects it when it is back.
- **The window:** Director opens in Edge or Chrome without an address bar. Settings, at the bottom, can get its own window instead (Electron, kept in Director's data folder), which has no browser bar on top.
- **On your phone:** Settings, On your phone. Your phone reaches this computer through Tailscale, a private network between your own devices; nothing is on the public internet. A phone is paired once with a code, can talk, answer and look, and gets a notification when the Director needs you. It can't change settings, add tools or start programs. The computer stays awake while this is on.
- **Playing:** agents work in their own copy of the game. The Play button on a finished card opens that copy, so you can see the work before it goes into your game. The Director can also put a Play button in the talk. Agents say themselves how their work is played (`ready_to_play`): a folder of a browser game, which Director shows straight from its files, or a command for anything else.
- **Pointing at problems:** press F6 in any game. The picture stops, you draw around what's wrong and write a few words, and the Director gets the picture, a close-up and what you were playing. This needs Director's own window, and it has to be open. Another key, or none, is in Settings. A game in exclusive fullscreen may come out black; windowed or borderless works.
- **Temp files:** everyone on the crew has a temp folder of their own, in Director's data folder. Profiles left by test browsers go after each turn, everything else once someone leaves or has been done for a day. Director never deletes anything in your own temp folder.
- **Pictures** come from the ChatGPT CLI's own image tool.
- **Tools** (Unreal, Unity, Godot, Blender, Meshy, ElevenLabs and others) are in the Tools tab. Ones you already set up for Claude or ChatGPT are found by themselves. Tools without a key, such as Tripo Studio, open your browser to sign in; Director keeps that login, renews it, and never shows it to the agents.
- **Safety:** by default agents stay in their folder and the CLIs screen risky commands. Full access is in Settings.

## Changing how it works

- `server/prompts.js` is what the Director and the crew are told, in plain words.
- `server/studio-tools.js` is what they can do in the app.
- `server/toolbox.js` is the list of ready tools.
- `web/` is the window. There is no build step: edit, then reload.

Projects' chats, pictures and tool keys are kept as plain files in `%LOCALAPPDATA%\Director`, inside your Windows account.

`node test/cloud.js` tries the cloud against a stand-in for it.

`node test/safety.js` checks that no one's work gets lost, on any system, without the CLIs.

`npm test` runs the whole studio against the real CLIs with stand-in models, so it costs nothing. The studio test needs macOS or Linux.

## Usage

The two meters at the top show how much is left on your Claude and ChatGPT plans, always the tightest general limit of each. Click them for every limit, when it fills up again, and what the work would have cost at API prices and in ChatGPT credits. The counts come from the records the two CLIs keep on this computer. Prices are in `server/prices.js`, with the date they were checked.

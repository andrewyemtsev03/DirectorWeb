# Director AI: promo website

## Goal
A promo website that makes visitors understand Director AI quickly, want it, and download it. Primary action: **Download the app**.

## Name
The app is being renamed. Use **Director AI** (first mention, titles) and **DAI** as the short form. Never call it just "Director" as a product name. "The Director" is the AI lead inside the app.

## Audience
Everyone: people who don't code, game makers, developers, creators and small teams. Plain words first; technical detail lower down.

## Confirmed facts (do not invent beyond these)
Source: the app's own README, copied to `design/app/APP-README.md`. It still uses the old name.
- You describe a project; one AI lead, the Director, asks about your goals, plans, assigns work to Claude and ChatGPT agents, reviews results and puts them together. Reports, spreadsheets, pitch decks, campaigns, websites, apps, games and more.
- Agents work at the same time, by default each in a separate copy. The Director reviews before merging. History lets you review or undo.
- You pick between looks, answer questions, give notes, preview unfinished work. In the app's own window, press F6 on a preview, draw around a problem and send a note.
- Phone: talk, answer and look from your phone over Tailscale, a private network between your own devices.
- Runs on Windows, macOS and Linux. Needs Node.js 22+ (the Windows start file offers to install it), Git, and at least one of the Claude CLI and ChatGPT CLI.
- Agents use the Claude or ChatGPT subscriptions those CLIs are signed into, by default. When one reaches its limit, affected agents wait and resume.
- Pictures come from the ChatGPT CLI.
- Chats, pictures and tool keys are plain files on your own computer. Work is still sent to the AI services you use; optional GitHub and cloud agents also send work out. Never claim "everything stays local".
- Tools: Blender, Unreal, Unity, Godot, Figma, Meshy, Tripo, PixelLab, ElevenLabs, Playwright, Chrome DevTools.
- Provisional download: https://github.com/andrewyemtsev03/Director (a zip to unzip and start; there is no installer or release yet).

## Unknown: ask the user, never make up
Price of the app, license, release date, privacy policy, contact and legal owner, user numbers, testimonials.

## Look (decided: the user pointed to the app itself)
The website is unmistakably the same product as the app, staged cinematically.
- Source of truth: `design/app/style.css` (colours, type, components), `design/app/backdrop.js` (flowing violet silk light), `design/app/logo.svg` (folded D with a play triangle; keep it exact), screenshots in `design/app/`.
- Near-black violet room, dark glass, thin neon edges, crew colours per agent. Saira for headings and buttons, Geist for text, JetBrains Mono for data.
- Central idea: **one light becomes many**. The logo's play mark throws a projector beam that splits into the crew's colours. `design/reference/beam-composition.png` shows the composition only; its black-and-white palette and serif are not used.
- The real app interface is the star, not stock art.

## Deliverable
A responsive static website in `site/`, English, plain HTML/CSS/JS, no build step. Works on phone and desktop; keyboard accessible; respects reduced motion.

## Acceptance criteria
- In five seconds a newcomer knows what it is and where to download.
- No invented facts, quotes, statistics or logos. Unknowns stay out of the public text and are listed for the owner.
- App pictures show the real interface with staged demo content, never the user's real projects or data.
- Nothing is published without the user's approval.

# App pictures

Real Director AI interface, invented demo project ("Lighthouse", a small game). No real user data.

| File | Pixels | Shown at | Suggested alt text |
|---|---|---|---|
| `studio.webp` | 3200 x 2000 | 1600 x 1000 (2x) | The Director AI window. On the left, the Director shows three art styles for a lighthouse game and asks which to use. On the right, three agents are working, one is waiting for review, one is next and one is finished. |
| `choice.webp` | 1418 x 1168 | 709 x 584 (2x) | A card asking "Which look should Lighthouse have?" with three pictures of the same scene. The paper cutout style is circled and the pixel style is crossed out. |
| `crew.webp` | 1686 x 1104 | 843 x 552 (2x) | Crew cards for the Lighthouse game: Priya, Noor and Tomas are working, Kofi's sound work waits for the Director to check, Elena is up next and Jonas is finished. |
| `history.webp` | 1290 x 774 | 645 x 387 (2x) | The project history: six changes with a time and an Undo button each, five of them marked with the name and color of the agent who made them. |
| `phone.webp` | 1170 x 2532 | 390 x 844 (3x) | Director AI on a phone. The Director asks how the game should end, and "The whole harbor lights up" is selected. |

## How they were staged

- Source: the unmodified web files of the official v2.1.4 release (tag commit 8214e08) for `studio.webp`, `crew.webp` and `phone.webp`. `choice.webp` and `history.webp` were captured from version 2.0.3 (commit b962b93) and look the same in v2.1.4; see the check below. The app's own server was never started; a small local server sent the web files and invented replies. No AI models were called.
- `studio.webp`: 1600 x 1000 window, Crew tab. All names, messages, times and activity are written by hand.
- `choice.webp`: the card from the same window after clicking "Circle it" on the first picture and "Cross out" on the third.
- `crew.webp`: the cards from the same window. The moving light on the working cards is caught at a slightly different moment than in `studio.webp`.
- `history.webp`: the History tab in a 1240 pixel wide window, so the rows are shorter.
- `phone.webp`: the app's own phone layout, at a later moment in the same project, with one option tapped. The one-time notification prompt was already dismissed.
- The three lighthouse pictures were drawn in code for this demo. They are not output from the app.
- Cards say "Claude" and "ChatGPT" without a model version; the app adds the version when it knows it. The usage meters are not shown (the button then reads "Usage"), so no numbers are invented.
- The pictures show the app in a browser window. The optional desktop window has the same controls with a taller title bar and wider margins.
- No picture shows the old product name. "Director" is only the AI lead.

## Checked against v2.1.4 (29 December 2026)

Both versions were rendered with the same demo data, with motion and random grain fixed, and compared pixel by pixel.

| File | Difference between 2.0.3 and 2.1.4 | Result |
|---|---|---|
| `studio.webp` | "Play the game" is now "Preview", "Project folder" is new, the "Art" tab is now "Media", and Kofi's "Play" is now "Preview" | Recaptured |
| `crew.webp` | Kofi's "Play" button is now "Preview" | Recaptured |
| `phone.webp` | "Art" in the bottom bar is now "Media" | Recaptured |
| `choice.webp` | None: 0 pixels differ | Unchanged |
| `history.webp` | None: 0 pixels differ in a repeat run. Another run differed by at most 1 of 255 levels, which also happens between two runs of v2.1.4 | Unchanged |

The suggested alt texts name none of the changed labels, so they still fit.

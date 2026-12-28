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

- Source: the web files (version 2.0.3, commit b962b93) of the public repository, in a temporary copy. The app's own server was never started; a small local server sent the web files and invented replies. No AI models were called.
- `studio.webp`: 1600 x 1000 window, Crew tab. All names, messages, times and activity are written by hand.
- `choice.webp`: the card from the same window after clicking "Circle it" on the first picture and "Cross out" on the third.
- `crew.webp`: the cards from the same window. The moving light on the working cards is caught at a slightly different moment than in `studio.webp`.
- `history.webp`: the History tab in a 1240 pixel wide window, so the rows are shorter.
- `phone.webp`: the app's own phone layout, at a later moment in the same project, with one option tapped. The one-time notification prompt was already dismissed.
- The three lighthouse pictures were drawn in code for this demo. They are not output from the app.
- Cards say "Claude" and "ChatGPT" without a model version; the app adds the version when it knows it. The usage meters are not shown (the button then reads "Usage"), so no numbers are invented.
- The old product name was changed to "Director AI" in the temporary copy. It does not appear as a product name in any picture.

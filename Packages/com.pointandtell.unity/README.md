# Point and Tell

Show your coding agent what you mean. Freeze the running game, click the object, type what is wrong and paste the note to Claude Code, Codex, Cursor or any other agent.

1. Press Play and play until something looks wrong.
2. Press **Tab**, or the orange **Point** button in the corner of the Game view.
3. Click the object, type what is wrong and press Enter. Leave as many notes as you like, also about an empty spot.
4. Press **Tab** or **Esc** to go on playing. All notes are in the clipboard and in `Library/PointAndTell/notes.md`.

| Control | Does |
| --- | --- |
| Shift and click | Makes the note about the place, not the object |
| Wheel | Up to the parent, or back down to the clicked part |
| Right click | Leaves the object out, to reach what is behind it. On an empty spot everything comes back |
| Start Over | Deletes the notes and their pictures |

**Tools > Point and Tell > Notes** lists the notes. Your agent ticks what it has done, and you see what to check in the game.

Every note also tells what happened just before: the values that changed, small pictures of the last three seconds and the errors from the Console.

Change the key in **Edit > Shortcuts** (on a Mac **Unity > Shortcuts**), under Point and Tell. Everything else is in **Tools > Point and Tell**.

Nothing of the package gets into your builds, and nothing is sent anywhere.

More, with a video and a demo project: https://github.com/ORIK222/unity-point-and-tell

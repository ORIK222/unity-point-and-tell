# Contributing

Thank you for helping. Small, focused pull requests are the easiest to review. For anything larger please open an issue first.

## Set up

Clone the repository and open it with Unity 6000.3. The package is in `Packages/com.pointandtell.unity` and can be edited right there. The rest of the project is the demo.

## Where things are

| File | Does |
| --- | --- |
| `Play/GameWatcher.cs` | Listens for the key in the running game and takes the frame |
| `Play/LastSeconds.cs` | Remembers small pictures and values of the last seconds |
| `Editor/PointMode.cs` | Freezes the game, the shortcut and the menu |
| `Editor/PointButton.cs` | The button in the Game view |
| `Editor/PointOverlay.cs` | The frozen picture, the highlight and the text field |
| `Editor/ObjectPicker.cs` | Finds the object under the pointer |
| `Editor/ObjectReport.cs` | Writes what the agent has to know about it |
| `Editor/PrefabFinder.cs` | Finds the prefab an object came from, which Unity forgets in Play Mode |
| `Editor/ErrorLog.cs` | Remembers the latest errors |
| `Editor/Notes.cs` | Keeps the notes, copies them and reads what the agent has ticked |
| `Editor/NotesWindow.cs` | The list of notes |

## Test

Open **Window > General > Test Runner** and run the tests of `PointAndTell.Tests` in Edit Mode. One of them starts and freezes a real game, so it needs the editor window and is skipped in batch mode.

Please add a test when you fix a bug, and a line to `Packages/com.pointandtell.unity/CHANGELOG.md` when users will notice the change.

## Good to keep

- Nothing of the package may get into a build.
- Notes are read by agents and by people, so they stay short plain text.
- The package works without URP, uGUI and the Input System. Code that needs one of them goes behind `POINT_URP`, `POINT_UGUI` or `POINT_INPUT_SYSTEM`.

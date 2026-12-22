# Changelog

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the versions follow [Semantic Versioning](https://semver.org).

## [0.2.0] - 2026-12-23

- A list of notes in Tools > Point and Tell > Notes. Change, delete or tick single notes. The agent ticks what it has done in `Library/PointAndTell/notes.md`, and the list shows what to check in the game.
- Every note tells what happened in the last three seconds: the values that changed and twelve small pictures. Can be switched off in the menu.
- Notes about a place and not an object, with Shift and click or with a button under the text field. An empty spot or the sky can be clicked too.
- Errors from the Console that came just before are part of the note.
- The place of a click is exact on meshes without a collider.
- Private values of Unity's own scripts are left out.

## [0.1.0] - 2026-12-23

First public version.

- Freeze the running game with Tab or with the Point button in the Game view.
- Pick meshes, skinned characters, sprites, particles, terrain and uGUI elements, no collider needed.
- Leave notes. Each one holds the object, its prefab, the script file, the live values and a picture with the object outlined.
- The notes go to the clipboard and to `Library/PointAndTell/notes.md`.

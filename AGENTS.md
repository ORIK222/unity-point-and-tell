# For coding agents

Point and Tell is a Unity editor package in `Packages/com.pointandtell.unity`. `Assets/Smugglers Cove` is only the demo. Read `CONTRIBUTING.md` for the layout and the tests.

- When the user mentions their notes, read `Library/PointAndTell/notes.md` and the pictures it names. Tick each note there when it is done.
- The cannon, the powder barrels, the chest and the lanterns of the demo have wrong values on purpose. Change them only when a note asks for it, and do not commit such changes.
- Serialized values are stored in the prefabs and the scene. A new default in a script does not change them.
- Every file in `Assets` and in the package needs its `.meta` file.

<p align="center">
  <img src=".github/media/logo.svg" width="96" alt="">
</p>

<h1 align="center">Point and Tell</h1>

<p align="center">
  Show your coding agent what you mean.<br>
  Freeze the running Unity game, click the object, say what is wrong, paste the note.
</p>

<p align="center">
  <a href="https://github.com/ORIK222/unity-point-and-tell/releases/latest"><img src="https://img.shields.io/github/v/release/ORIK222/unity-point-and-tell?color=ff9e1a&label=release" alt="Latest release"></a>
  <img src="https://img.shields.io/badge/Unity-6000.0%2B-222" alt="Unity 6000.0 or newer">
  <a href="LICENSE"><img src="https://img.shields.io/badge/license-MIT-222" alt="MIT license"></a>
</p>

![A cannonball falls short. The game is frozen, the cannon clicked and described in one sentence. The agent changes the speed and the next shot hits.](.github/media/demo.webp)

<p align="center"><a href="https://github.com/ORIK222/unity-point-and-tell/releases/latest/download/point-and-tell.mp4">Watch the whole video (46 s)</a></p>

"The barrel on the left, no, the other one, it explodes too weakly." You see at once what is wrong in your game, but the agent has to guess which object, which script and which value you are talking about. Point at it instead.

## Install

In Unity open **Window > Package Manager**, press **+**, choose **Install package from git URL** and paste:

```
https://github.com/ORIK222/unity-point-and-tell.git?path=/Packages/com.pointandtell.unity
```

There is nothing to set up. It works with Claude Code, Codex, Cursor and any other agent that can read text.

## Use

1. Press Play and play until something looks wrong.
2. Press **Tab**, or the orange **Point** button in the corner of the Game view. The game freezes and the object under the pointer lights up.
3. Click it, type what is wrong and press Enter. Leave as many notes as you like, also about an empty spot or the sky.
4. Press **Tab** or **Esc** to go on playing. All notes are in your clipboard, ready to paste.

| Control | Does |
| --- | --- |
| Shift and click | Makes the note about the place, not the object: something is missing here, nobody can walk here. The buttons under the text field do the same |
| Wheel | Up to the parent, or back down to the clicked part |
| Right click | Leaves the object out, to reach what is behind it. On an empty spot everything comes back |
| Start Over | Deletes the notes and their pictures |

Change the key in **Edit > Shortcuts** (on a Mac **Unity > Shortcuts**), under Point and Tell.

### The list of notes

**Tools > Point and Tell > Notes** keeps everything you have pointed at, so you do not have to.

<img src=".github/media/notes.webp" width="520" alt="The list of notes. Two are still to be done, two are ticked under the title Done, check it in the game">

Your agent ticks a note when it is done, and the list shows you what to check in the game. Still wrong? Untick it, change the words if you like, and it goes to the agent with the next **Copy**. Notes that are done are not sent again.

## What the agent gets

This is the first note from the video, shortened a little:

```
1. The ball falls short, it should hit the floating barrels
   Object: On the Pier/Cannon (from Assets/Smugglers Cove/Prefabs/Cannon.prefab)
   Clicked part: On the Pier/Cannon/Carriage/Gun
   Scene: Assets/Smugglers Cove/Smugglers Cove.unity
   Click: at (-2.127, 2.385, -0.029), 8.526 m from camera "Main Camera"
   Script: Cannon in Assets/Smugglers Cove/Scripts/Cannon.cs
       muzzleSpeed: 9
       reloadSeconds: 1.6
       recoil: 0.45
       not in the Inspector: readyAt = 28.019
   Components: MeshFilter (Assets/Smugglers Cove/Models/Cannon.fbx), MeshRenderer, BoxCollider
   Materials: Assets/Smugglers Cove/Materials/Cannon.mat
   Picture, the object is outlined: Library/PointAndTell/2026-12-22_23-43-15-240.png
```

<img src=".github/media/picture.webp" width="560" alt="The frozen frame with the cannon outlined in orange">

Claude Code needed nothing else. It worked out the speed, 16 instead of 9, and changed it in the prefab, where the value is really stored.

### The last seconds

One frozen frame cannot show that something jerks, slides or opens too slowly. So every note also tells what happened just before: which values of the script changed and twelve small pictures of the last three seconds.

```
   Changed in the last 2.6 s, oldest first, the last value is now:
       open: false, false, false, true, true, true, true, true, true, true, true, true
       amount: 0, 0, 0, 0.01, 0.04, 0.07, 0.09, 0.12, 0.15, 0.18, 0.21, 0.21
```

<img src=".github/media/before.webp" width="700" alt="Twelve small pictures of the game, from left to right and from top to bottom. The cannon fires, the smoke drifts away and the chest begins to open">

Errors from the Console are there too, if there were any in the last ten seconds, with the file and line they came from.

### Without pasting

The same text is in `Library/PointAndTell/notes.md`. Add this line to your `AGENTS.md` or `CLAUDE.md`, and "look at my notes" is enough:

```
When I mention my notes, read Library/PointAndTell/notes.md and the pictures it names. Tick each note there when it is done.
```

## Try the demo

Clone this repository and open it with Unity 6000.3. In the scene `Assets/Smugglers Cove/Smugglers Cove.unity` four things are wrong on purpose: the cannon, the powder barrels, the chest and the lanterns. Point at one and let your agent repair it.

## Good to know

- **No colliders needed.** Meshes, skinned characters, sprites, particles, terrain and uGUI elements can be picked.
- **Your scripts come first.** Scripts from packages are listed only if there is nothing else on the object.
- **Private.** Nothing is sent anywhere. Notes and pictures stay in the `Library` folder of your project. Fields whose names contain password, secret, token, credential or API key are written as "(hidden)", but read a note before you give it to anybody.
- **Not in your builds.** The package exists in the editor only.
- **Light.** The last seconds are remembered four times a second. In the demo that takes well under a millisecond each time. Switch it off in **Tools > Point and Tell > Remember the Last Seconds** if you do not need it.

Made with Unity 6000.3 on macOS. The tests pass with URP and with the Built-in Render Pipeline, with and without the Input System. HDRP, Windows and Linux have not been tried yet, reports are welcome.

Not yet: UI Toolkit interfaces, things drawn without a Renderer (`Graphics.DrawMesh`, VFX Graph, Entities), and pointing outside of Play Mode.

## Contributing

Bug reports and ideas are welcome in the [issues](https://github.com/ORIK222/unity-point-and-tell/issues). [CONTRIBUTING.md](CONTRIBUTING.md) explains how the code is laid out and how to run the tests.

## License

[MIT](LICENSE). The models, textures and sky of the demo are CC0 works from [Poly Haven](https://polyhaven.com), listed in [Credits.txt](Assets/Smugglers%20Cove/Credits.txt).

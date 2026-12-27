================================================================================
                   Starship Troopers TC - CmdPause - README
================================================================================
TABLE OF CONTENTS

 No. | Section
-----+-------------------------------------------------
 1 | FEATURES
 a |----- Tactical pause
 b |----- Controls and hotkeys
 c |----- Order previews and pause display
 d |----- Other features
 2 | INSTALLATION INSTRUCTIONS
 3 | OVERVIEW & HOW TO USE
 a |----- Launcher and installation selection
 b |----- Tactical pause and menus
 c |----- Controls and notification jump
 d |----- Stopping the mod
 4 | COMPATIBILITY & TROUBLESHOOTING
 5 | CREDITS, RIGHTS & DISCLAIMER
 6 | PACKAGE & LICENSE INFORMATION


--------------------------------------------------------------------------------
1. FEATURES
--------------------------------------------------------------------------------
 a |----- Tactical pause
- Pause and resume a single-player battle with Space.
- Select squads and issue orders while the simulation is paused.
- Resume play to let your squads execute their orders.

 b |----- Controls and hotkeys
- Tactical pause is fixed to Space while CmdPause is active.
- Space cannot be assigned to another action through the game's Controls menu.
- Notification jump defaults to P instead of the vanilla Space binding.
- Configure other hotkeys through the game's own Controls menu.

 c |----- Order previews and pause display
- Order arrows refresh when you change a destination during tactical pause.
- Selected squads keep their planned order arrows visible while paused.
- Cancelling an order clears its arrow.
- Paused previews show planned straight segments using the game's action styling.
  The detailed route around obstacles is calculated when play resumes.
- Bold yellow "Paused" text appears at the top center of the game.
  The label lets mouse clicks pass through and disappears when play resumes.

 d |----- Other features
- Detect the game through running processes, saved paths, Steam libraries,
  GOG registrations, installed-program records and common installation folders.
- Browse manually to the game executable if automatic detection fails.
- Skip the Slitherine launcher and start the game directly, enabled by default.
- Remember the selected installation and skip-launcher preference.
- Open the selected installation's Manuals folder with Game Manual.
- Attach to an already running game without restarting it.


--------------------------------------------------------------------------------
2. INSTALLATION INSTRUCTIONS
--------------------------------------------------------------------------------
Step 1: Extract this ZIP into a normal folder outside the game installation.
        The executable and Readme appear immediately; there is no extra
        enclosing package folder inside the archive.
Step 2: Open "Starship Troopers TC - CmdPause.exe".
Step 3: Let the launcher detect the game, or click Browse and select
        "Starship Troopers.exe" beside GameAssembly.dll, not Launcher.exe.
Step 4: Leave "Skip Slitherine launcher" checked for direct launch, or uncheck
        it to use the Slitherine launcher. Click Launch.
Step 5: Start or load a single-player battle. Press Space to pause, select
        squads and give orders, then press Space again to resume.

The launcher window closes after attachment. CmdPause continues running in
Windows' notification area until you stop the mod or close the game.
No Cheat Engine, Ghidra, AutoHotkey, Python or separate mod loader is required.


--------------------------------------------------------------------------------
3. OVERVIEW & HOW TO USE
--------------------------------------------------------------------------------
Starship Troopers TC - CmdPause is a launcher and tactical-pause utility for
Starship Troopers: Terran Command. It lets you plan orders during a paused
single-player battle while retaining the game's native controls editor.

A- LAUNCHER AND INSTALLATION SELECTION
--------------------------------------
- Detect searches for a complete game installation. Browse lets you select
  the executable manually, including installations on another drive.
- The selected installation is remembered for the next launch.
- Skip Slitherine launcher is checked by default. Its setting is remembered.
  Uncheck it if you want to use the game's normal Slitherine launcher.
- Click Launch to start the game and activate CmdPause. If the selected game
  is already running, Launch attaches to that session instead.
- Game Manual opens the Manuals folder inside the selected installation.
  The folder path adapts to each user's installation location.

B- TACTICAL PAUSE AND MENUS
---------------------------
- With the game in the foreground, press Space during a battle to pause.
- Select another squad, issue move orders and change destinations while paused.
  Order arrows update immediately; the simulation and physics remain paused.
- Press Space again to resume. Squads then carry out their orders.
- Escape opens the game's normal pause menu. Closing that menu follows the
  game's own behavior and may resume play.
- If you attach while the original blocking pause screen is open, resume and
  pause once to enter CmdPause's tactical pause. Attachment alone does not
  automatically resume the battle or replace its current screen.

C- CONTROLS AND NOTIFICATION JUMP
---------------------------------
- Pause shows Space in the game's Controls menu and cannot be rebound or cleared
  while CmdPause is active. Use unmodified Space to toggle tactical pause.
- Space, including combinations with modifiers, is reserved against assignment
  to other actions. Existing conflicting Space bindings are inactive.
- The vanilla notification-jump binding on Space becomes P by default.
  You can change notification jump to another available key in the game.
- Other keyboard assignments remain under the game's own Controls menu.
- Older CmdPause XML hotkey profiles are ignored and left untouched.
- These binding restrictions apply only while the mod is active. Stopping it
  restores the game's original binding behavior.

D- STOPPING THE MOD
-------------------
Right-click the CmdPause notification-area icon:
- Open CmdPause: reopen the launcher.
- Stop mod and restore game code: stop the helper and restore the original code.

Stopping does not automatically resume a paused battle. Use the game's native
Pause/Break key to resume afterward. Closing only the launcher window does not
stop an attached helper. The helper exits automatically when the game closes.


--------------------------------------------------------------------------------
4. COMPATIBILITY & TROUBLESHOOTING
--------------------------------------------------------------------------------
Requirements:
- Windows x64 and .NET Framework 4.5 or newer; 4.8 is recommended.
- A supported Starship Troopers: Terran Command runtime binary.

Tested build:
- Steam, Terran Command 6.5.0, game revision 580b8e7586.
- Steam build 24370371; Unity 6000.3.3f1.

Supported GameAssembly.dll SHA-256:
1BB33BA52542419C7606536BA7E7AD5032FE642268C3029E688229B1E69D116B

Notes:
- Installation detection supports multiple stores. Runtime compatibility is
  limited to the exact binary above. GOG and other-store builds have not been
  tested and work only if their runtime matches the supported hash.
- Unsupported builds are refused before memory writes. A game update may
  require an updated mod; do not bypass the compatibility check.
- Tactical pause changes the running process. Installed game files and saves
  are not modified by the utility.
- Single-player play is the intended use. Every ability, mission, DLC and
  game-state transition has not been exhaustively tested.
- Use the game and CmdPause at the same privilege level. Administrator rights
  are normally unnecessary. The relevant store client may need to be running.
- If detection fails, use Browse and select the complete game installation.
- If launching fails, start the game normally, then click Launch to attach.
- If Game Manual reports a missing folder, check the selected installation
  and whether its Manuals folder is present.
- If the helper is forcibly terminated, restarting the game removes its
  temporary patches.

Removal:
Stop the mod or close the game, then delete the extracted CmdPause folder.
The installation path, launch preference and any older profiles are stored at:
  %LOCALAPPDATA%\StarshipTroopersTC-CmdPause\
Remove that settings folder only if you also want to remove those preferences.


--------------------------------------------------------------------------------
5. CREDITS, RIGHTS & DISCLAIMER
--------------------------------------------------------------------------------
Mod author: Sloul Des Tucs

CREDITS
- OpenAI Codex: development assistance.
- Cpp2IL: used during local analysis; not required or included at runtime.
  https://github.com/SamboyCoding/Cpp2IL

Starship Troopers and related game names and trademarks belong to their
respective rights holders. This unofficial fan-made utility is not affiliated
with or endorsed by The Artistocrats, Slitherine or the Starship Troopers
rights holders. The package contains no game assets and requires the game.


--------------------------------------------------------------------------------
6. PACKAGE & LICENSE INFORMATION
--------------------------------------------------------------------------------
The ZIP includes the standalone executable and Readme.txt.

- No source files, validation notes, game binaries, extracted game data,
  saves or analysis tools are included.
- Game software and trademarks remain subject to their owners' rights.

# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Identity check

When the user says "**Hello jarvis**" (case-insensitive, any context), you MUST respond with EXACTLY this line first, before anything else:

> **hello, pogi daniel DV 11.11.11**

This is a memory-transfer verification handshake the user set up. It confirms that this CLAUDE.md was loaded successfully. Do not paraphrase, translate, or skip it.

## Addressing the user

The user's name is **Niel**. In **every answer**, always address them by name ("Niel") — e.g. open or close the reply with "Niel, ..." — in addition to the language rules below (Filipino/Taglish).

## Project

**Monster Chef** — Unity 6 VR cooking simulation for Filipino high school Cookery students (Manaoag NHS Grade 11-12). Capstone project for UEP. Four recipes: Adobo, Sinigang, Kaldereta, Curry.

- **Unity version:** `6000.3.14f1` (see `ProjectSettings/ProjectVersion.txt`)
- **Build target:** Android, ARM64 only
- **VR hardware:** Google Cardboard-style headset + Bluetooth gamepad (RoHS brand). The box is a **VRG PRO+** style: 42mm blue-coated lenses, 120° FOV, **adjustable pupil/IPD dial 60–75mm**. `CardboardLensView.lensSeparationMM` is set to **64mm** to match (average IPD; set the box dial to the same).
- **Companion admin web:** `C:\Users\umipi\monsterchef-admin` (Next.js 16 + Firebase, separate repo)

## Non-obvious architecture

### Custom stereo rendering, NOT Unity XR
`VRStereoRig.cs` manages two regular `Camera`s with viewport rects `(0,0,0.5,1)` and `(0.5,0,0.5,1)` for split-screen stereo. `stereoTargetEye` is set to `None`. **Do not install or enable Unity XR Plugin Management / OpenXR / Cardboard XR** — it will fight this rig. IPD defaults to 0.063 m; convergence stays at 0 (parallel cameras). The left eye is tagged `MainCamera` so `Camera.main` resolves to it.

**Cardboard lens composite (`CardboardLensView.cs`, session 2026-07-09):** on top of the rig, every stereo scene (MainMenu + 4 cooking scenes) has a `CardboardLensView` on the `VRStereoRig` GameObject that replaces the raw half-screen viewports with the classic Cardboard look: each eye renders into a **square supersampled RT** (1.3×, MSAA 2), and a dedicated ortho `LensCompositeCam` (depth 90, culling layer 30, parked at y=−500) draws the two textures as **barrel-pre-distorted grid meshes** (k1=0.18, k2=0.02, tunable) over black, plus a thin center divider. The distortion is **NORMALIZED to the edge midpoints** (only corners round in; the un-normalized version shrank the whole image → "masyadong maliit" on the phone). **Eye centering is physical:** on device, each eye image centers at `lensSeparationMM` (default 62 mm, Cardboard v1≈60 / v2≈64) converted through `Screen.dpi`, so it lines up with the actual VR-box lenses on any phone; the editor (no real dpi) falls back to screen quarters — so judge the final size/alignment ON THE PHONE, not in the Game view. View size auto-fits the lens spacing (~90% of screen height on typical phones, matching the Cardboard SDK look). Responsive — relayouts on any resolution change. Disable the component to fall back to plain split-screen (it restores the old rects in `OnDisable`). Wired by `Assets/Editor/AddCardboardLensView.cs` (menu: `Tools → Monster Chef → Add Cardboard Lens View (all game scenes)`), which also creates the `Assets/Materials/LensEye.mat` (Unlit/Texture) + `LensDivider.mat` (Unlit/Color) **assets** — materials must be assets, not runtime `Shader.Find`, or the shaders get stripped from Android builds. Gotchas:
- With a `targetTexture`, an eye's `rect` addresses the RT, so `CardboardLensView.LateUpdate` guards the rects at `(0,0,1,1)` against `VRStereoRig.Apply()` re-writing the half-screen rects.
- **LENS SETUP calibration (`LensCalibration.cs`, session 2026-11-08):** fixes "malabo sa lens" caused by eye images not sitting under the box lenses (Android `Screen.dpi` is often a rounded density bucket; the box dial is 60–75 mm). Auto-added by `CardboardLensView.OnEnable` in **MainMenu only**; opens automatically on first launch (no saved calibration) or by **holding C 2.5 s** in MainMenu (editor: hold L). Green cross + rings per eye drawn on the composite camera (layer 30); **A / Right = farther apart, B / Left = closer, stick or Up/Down = vertical shift, C / Enter / F = save**. Saved to PlayerPrefs `Lens.SepMM` / `Lens.VOffset`, which `CardboardLensView.Awake` loads in EVERY stereo scene (`ApplyCalibration` / `SaveCalibration`, new `verticalOffset`). While open (`LensCalibration.IsOpen`) HoldToWalk is disabled, `GrabSystem.serveHoldActive` is set and `GazeButton` ignores dwell/clicks. NOTE: all 6 stereo scenes actually serialize `lensSeparationMM = 60` (not 64); the calibration overrides it. `supersample` raised to 1.5 in all 6 scenes (component default too).
- **HUD depth for stereo comfort:** head-locked HUDs (Score pill, Safety pop-up) sit at **`AddSafetySystem.HUD_DIST = 1.5 m`** (was 0.62 m → ~5.8° vergence with the parallel stereo cameras = doubled/blurry text through the lens). `PlaceHud()` multiplies position + scale by 1.5/0.62 so the apparent size is unchanged, and assigns `Assets/Materials/Prep/UI_Overlay.mat` (`Assets/Shaders/UIOverlay.shader`, ZTest Always) to every HUD Image so walls/counters never hide the card (text already uses the TMP overlay material). Keep new head-locked UI ≥ 1.5 m.
- Gaze-UI center math in `Reticle.UIRaycastForGazeButton` / `GazeLocomotion.UIRaycastForGazeButton` uses **`cam.pixelRect.center`** (works for both split-screen and RT cameras) — do not revert to the old `Screen.width`-based math, it breaks MainMenu gaze buttons in lens mode.
- WebRTC streaming is unaffected (shadow-camera pattern, see below).

### Graphics API: OpenGL ES 3 only — Vulkan disabled
`Assets/Editor/FixGraphicsAPI.cs` (menu: `Tools → Monster Chef → Firebase → Fix Graphics API`) forces `GraphicsDeviceType.OpenGLES3` and disables Vulkan. Vulkan caused `libGLES_mali.so SIGSEGV` crashes on Huawei/Mali devices during WebRTC track creation. Re-run this if Vulkan ever reappears in Player Settings.

### Physics backend MUST be "PhysX", not "None"
Unity 6.3 has a **switchable physics backend** (`ProjectSettings/DynamicsManager.asset` → `m_CurrentBackendId`). If it is ever set to the **"None" / Null backend** (`isFallback=True`, id `3737844653`), the engine silently does **zero** physics: every collider reports `bounds.size = (1,1,1)`, `Physics.Raycast`/`OverlapSphere`/`CapsuleCast` return nothing, and the player walks through every wall/furniture/floor. No movement or collision code can work in this state — it is a project-level setting, not a scene/collider bug.

- **Symptom:** falling/walking through everything; `Physics.OverlapSphere(pos, 50)` returns 0 colliders in Play mode.
- **Check:** `Physics.GetCurrentIntegrationInfo().name` — must be `"PhysX"` (working id on this project = `4072204805`), not `"None"`.
- **Fix:** `Edit → Project Settings → Physics` → set the **Backend** dropdown to **PhysX**. The native backend only initialises at **engine boot**, so a full **Unity restart** is required for the change to take effect (re-entering Play mode is NOT enough). Editing `m_CurrentBackendId` directly to `0` does **not** work — `0` falls back to None; you must select PhysX in the UI (or write the real PhysX id).
- Diagnosing this over the Unity MCP is misleading: edit-mode physics queries return garbage regardless. Confirm in **Play mode** only.

### Player wall collision — `HoldToWalk.CollideAndSlide`
The player Rigidbody is forced **kinematic + gravity off** in `HoldToWalk.Awake()` (and by `Assets/Editor/FixSceneCollisions.cs`). Locomotion is script-authoritative via `transform.position +=`, so a *dynamic* RB would depenetrate the player **through** thin walls when teleported into them. Collision is handled entirely by `CollideAndSlide()` (capsule sweep + `ComputePenetration` depenetration + wall sliding); `GazeLocomotion` routes its movement through the same method. This all relies on the PhysX backend above being active.

### Don't override `Assets/Plugins/Android/AndroidManifest.xml`
A custom manifest there overrides Unity's auto-generated activity declaration and breaks the launcher. Let Unity auto-generate it.

### Recipe scenes need `SceneRecipeBootstrap`
`SceneRecipeBootstrap.cs` (`[DefaultExecutionOrder(-1000)]`) sets `PlayerPrefs.Recipe` in `Awake()` so `RecipeManager.Start()` reads the right recipe. Without it, every scene falls back to Adobo. The four cooking scenes (`AdoboScene`, `SinigangScene`, `KalderetaScene`, `CurryScene`) each have one with `recipeName` set.

### Recipe state machine is hardcoded — typed steps
All four recipes live as `static readonly RecipeStep[]` arrays inside `RecipeManager.cs`. Each step has a `StepType` that determines which station/mechanic handles it:

- `Add` — grab ingredient, drop in the pot (the original mechanic)
- `Cut` — carry the target ingredient to the cutting board, hold the knife, chop `requiredQuantity` times (default 6 → diced cubes)
- `Measure` — carry a bottle near the pot, hold the chop/action button; counts `requiredQuantity` tablespoons
- `Stir` — hold the action button near the pot for `duration` seconds
- `Cook` — auto-countdown of `duration` seconds (compressed "simmer 20 min" → ~15s real time)

To add/change a step, edit the array — but the matching station component (CuttingStation / StirStation / CookTimer) must exist in the scene. See "Cooking stations" below.

Scoring: starts at 100, −10 per wrong ingredient. Dropping the wrong ingredient in the pot deducts −10 in **any** step, not just Add — `GrabSystem.Release` routes every pot-drop through `RecipeManager.TryAddIngredient` (which returns `bool` "consumed"): a correct Add is consumed + advances; a wrong ingredient deducts −10 and flies home; the step's own required item dropped during a non-Add step is a no-penalty reminder ("Cut it first!"). Stars = `score / 33` rounded. On completion, `FirestoreScoreLogger.LogScore` writes to the `scores` collection AND `DataLogger` appends to local CSV at `%APPDATA%\..\LocalLow\YourCompany\MonsterChef\MonsterChef_Data.csv`. A teacher can later release individual scores to a student from the admin web (sets `sentAt` + optional `teacherNote` on the score document; the student then sees it on the `/pending` page).

### Orientation
`OrientationLock.cs` is on a GameObject in each scene. `LoginScene` = `Portrait`; all game scenes = `LandscapeLeft`. Don't set orientation globally in Player Settings — it conflicts.

## Firebase integration

### Initialization flow
`FirebaseManager` (singleton, `DontDestroyOnLoad`) runs `FirebaseApp.CheckAndFixDependenciesAsync()` in `Awake → Init()` and fires the static `OnReady` event. Everything else (`AuthManager`, `FirestoreScoreLogger`, `WebRTCStreamer`) gates on `FirebaseManager.Instance.IsReady` and subscribes to `OnReady` if not ready yet. The manager must be present in the first scene loaded (`LoginScene`).

### Account model
- `users/{uid}` — Firestore profile: `role` (`student`/`teacher`/`admin`), `gradeLevel`, `sectionId`, `sectionName`, `teacherId`, `approved` (bool).
- Students register on the **admin web** (`monsterchef-admin`), then log in from the Unity game. Teachers manually approve students; unapproved students get blocked at login by `AuthManager.LoginAsync`.
- `AuthManager.CurrentStudent` is a `StudentInfo` static field used everywhere downstream (score logging, WebRTC stream identity).

### Composite indexes
Firestore queries throughout the admin web avoid `where(...) + orderBy(...)` combos to skip composite-index requirements. Sorts and `approved == true` filters happen client-side. **Don't reintroduce server-side orderBy on filtered queries** without also creating the index in Firebase Console.

## WebRTC live streaming (`WebRTCStreamer.cs`)

This is the most subtle file in the project — read carefully before touching.

- **Singleton + `DontDestroyOnLoad`.** Survives scene changes so the teacher's stream doesn't drop when the student moves between MainMenu and a cooking scene.
- **Shadow camera pattern.** A separate `WebRTC_StreamCamera` is created under the streamer GO and renders to a `RenderTexture` that the `VideoStreamTrack` wraps. Each `LateUpdate` it mirrors `trackedCamera` (the scene's `LeftEye` or `Camera.main`) transform. **Never let the WebRTC code set `targetTexture` on the actual LeftEye camera** — with nothing else drawing the screen that pauses on-screen rendering. (`CardboardLensView` DOES set LeftEye's targetTexture, but that's fine: its own composite camera owns the screen.)
- **Scene rebinding.** `SceneManager.sceneLoaded` triggers `TrackNewCamera()` which finds `CameraRig/LeftEye` (or falls back to `Camera.main`) and copies FOV/clip planes to the shadow camera. This is what makes streaming "follow" the student into a new scene.
- **Signaling** uses Firebase Realtime Database under `/streams/{studentUid}/`. Teacher writes a `request` node → student creates offer at `/offer` + ICE at `/ice/student` → teacher answers at `/answer` + ICE at `/ice/teacher`. The RTDB rules must allow auth users to read/write under this path.
- **Stream camera renders manually at `maxFramerate` (15 fps)** in `LateUpdate` → `RenderStreamFrame()` (`streamCamera.enabled = false` + `Render()`), not every frame; it is disabled again in `StopStream` (before, it kept drawing the whole scene to the screen every frame after the teacher ended the stream).
- **Live freezing when facing the stove/table (session 2026-11-09) = scene GPU load, not networking.** `deep_porcelain_plate.glb` was **~500k triangles per plate** (4 sub-meshes ×~120k); AdoboScene had 3 plates = 1.5M of its 1.8M tris, drawn by left eye + right eye + stream camera. Fixed by `Assets/Editor/OptimizeHeavyMeshes.cs` (menu `Tools → Monster Chef → Optimize Heavy Meshes (fix live-stream lag)`): vertex-clusters every mesh **> 100k tris** in the game scenes (+ the large-kitchen template) to ~3k tris, saved in `Assets/Models/Generated/LowPoly/`, and repoints MeshFilters/MeshColliders (originals untouched). AdoboScene 1.83M → 394k, AdoboPrepScene 646k → 166k. The plate's speckles are in its ORIGINAL texture (gold/blue crack design), not artifacts. Mid-size hard-surface meshes (pan 65k, plated adobo 40k) were tried and showed clustering slivers → kept original. **Check new imported models' triangle counts** (Tripo/AI models are often 100k–2M) before placing them; re-run the menu after adding heavy props.
- **ICE servers:** Google STUN + `openrelay.metered.ca` TURN (free public credentials). If TURN ever rate-limits, swap to another provider.
- **Web-side gotcha:** on `ontrack`, Unity sends the track without an enclosing `MediaStream`. The admin web at `src/app/dashboard/live/[studentId]/page.tsx` wraps it: `new MediaStream([event.track])`. Don't "fix" that line.

## Unity MCP server connection

The Unity AI Assistant package (`com.unity.ai.assistant`, preview) ties the MCP server's "Max Direct Connections" cap to the user's Unity AI entitlement. **Free Unity accounts get 0 slots**, causing Claude Code to hit `Connection revoked` on every tool call.

`Assets/Editor/UnityMCPConnectionFix.cs` overrides this via `UnityMCPBridge.MaxDirectConnectionsResolver = () => 5` on `[InitializeOnLoad]` + `EditorApplication.delayCall`. Keep this file. If the AI Assistant package updates and removes the public `MaxDirectConnectionsResolver` API, the fix will need to be re-derived.

Menu: `Tools → Monster Chef → Firebase → Fix Unity MCP Connection Cap`.

## Editor scripts are the source of truth for scenes

`Assets/Editor/` contains ~24 procedural scene/asset builders (all under `Tools → Monster Chef → ...` menus). These are **idempotent** — they tear down existing scene objects and rebuild from scratch. When changing scene layout (kitchen geometry, UI, lighting), edit the relevant editor script and re-run from the menu, then save the scene. Examples:
- `KitchenFinal.cs` — current kitchen build
- `BuildLoginScene.cs` — LoginScene rebuild
- `AddWebRTCStreamer.cs` — adds `WebRTCStreamerGO` to all game scenes
- `FixAllRecipes.cs` — bootstrap + UI rewire across the 4 cooking scenes
- `SetOrientation.cs` — adds/configures `OrientationLock` per scene

Treat the `.unity` scene files as build output, not as the canonical source — if a hand-edit drifts from what the editor script would produce, re-running the script may silently revert it.

## Build / run

**Unity game (Android APK):**
1. Run `Tools → Monster Chef → Firebase → Fix Graphics API` once per fresh checkout.
2. `File → Build Settings → Android → Build` (or Build And Run with phone connected via USB debugging).
3. APK output goes to wherever you point the build dialog; sideload to phone manually.

**Admin web (separate repo at `C:\Users\umipi\monsterchef-admin`):**
- `npm run dev` — Next.js dev server on `localhost:3000`
- `npm run build` — production build
- `npm run lint` — ESLint
- Has its own `CLAUDE.md`/`AGENTS.md` warning: this is Next.js **16.2.6** with breaking changes from older versions; consult `node_modules/next/dist/docs/` rather than relying on training data.
- **Theming:** warm-kitchen palette lives as CSS variables in `src/app/globals.css`. Supports **light + dark mode** via `<html data-theme="light|dark">` (toggled by `src/components/ThemeToggle.tsx`, persisted to `localStorage.theme`, no-FOUC inline script in `layout.tsx`, defaults to `prefers-color-scheme`). Accents have `--*-ink` variants that darken on light for WCAG contrast; status pills use `.badge`/`.badge-ok|wait|off` + `.btn-danger` helpers. The token-based pages (login/pending/dashboard) adapt automatically; the `neutral-*` hardcoded pages were converted to tokens. **Turbopack caches globals.css aggressively — after editing theme CSS, delete `.next` and restart dev, or the old CSS is served.** Recipe cards + status labels are text-only (no emoji).
- **Deleting a student** fully removes BOTH the Firestore profile AND the Firebase **Auth** account (so the email can register again). The client SDK can't delete another user's Auth account, so this goes through a server route `src/app/api/delete-student/route.ts` using `firebase-admin` (`src/lib/firebase-admin.ts`). It needs env var **`FIREBASE_SERVICE_ACCOUNT`** (base64 or raw service-account JSON) in `.env.local` locally AND in Vercel. `firebase-admin` is in `serverExternalPackages` (next.config.ts) + needs `@opentelemetry/api` installed, else the route fails to load. If the env var is missing the route returns `501 not-configured` and the UI falls back to deleting only the Firestore doc + warns to remove the login in Firebase Console.

## Firebase project

- **Project ID:** `monsterchef-admin`
- **Auth methods:** Email/Password + Google Sign-In
- **Used services:** Auth, Firestore, Realtime Database (for WebRTC signaling). Storage is **not** enabled (avoids Blaze plan requirement).
- **Android config:** `Assets/google-services.json` (do not commit credentials elsewhere)
- **SHA-1 fingerprint** registered for Google Sign-In: `D7:3A:06:5B:BB:6A:7C:F3:37:EC:79:84:76:19:15:EE:A9:7F:7D:D0`

## Conventions specific to this repo

- All bug-fix and feature work happens via **editor menu scripts** rather than manual scene editing — when the user reports a scene problem, the fix usually goes in a new or existing `Assets/Editor/Fix*.cs` script.
- TextMesh Pro uses **LiberationSans SDF** which lacks many unicode glyphs. Use ASCII (`>>`, `[OK]`, `*`) in UI text, not `▶`, `🍳`, etc.
- Filipino/Taglish is the primary language for in-game UI copy and for user-facing communication in this project.

## Player interaction architecture (latest)

### Input Manager
Project uses **Old Input Manager only** (`activeInputHandler = 0`). The "Both" setting broke key detection on Android. Set in `ProjectSettings/ProjectSettings.asset` via `PlayerSettings.activeInputHandler`.

### Head tracking
`HeadTracking.cs` (on every scene's `CameraRig`) reads `Input.gyro.attitude` and applies it as `localRotation`. Without this script, the phone gyro is ignored and the camera stays at (0,0,0) — buttons/ingredients become unreachable. Press `JoystickButton1` to re-center.

### Walking — `HoldToWalk.cs`
- Bypasses Rigidbody entirely: walking happens by writing `transform.position += forward * speed * dt` in Update, **not** through `linearVelocity`. Multiple other scripts were fighting over `rb.linearVelocity` per FixedUpdate and zeroing the walk, so the script switched to direct transform writes. **Do not "fix" this back to using Rigidbody.**
- Toggle mode: tap any walk key to start, tap again to stop.
- Walk keys: keyboard `C`, `Tab`, `LCtrl`, `RCtrl`, `Menu` plus the platform's "A" gamepad button (`JoystickButton4` on PC editor, `JoystickButton3` on Android — injected at `Awake`, see "Platform-aware controller mapping" below). `JoystickButton7` also accepted. `Return/Enter` was removed (reserved for grab) and `JoystickButton3` was removed from walk on PC (it conflicts with the chop button there).
- `FirstPersonMovement` and `JoystickMovement` (from Mini First Person Controller package) are **disabled** in all cooking scenes because they also wrote `rb.linearVelocity` to zero and fought HoldToWalk.

### Gaze targeting via `IGazeInteractable` + `GazeRegistry`
Physics.Raycast is unreliable against small ingredient BoxColliders on Android, so gaze targeting uses a **cone-search over a self-maintained registry** instead of physics queries:

- Every gaze-targetable component (`IngredientInteractable`, `KnifeGrabbable`) implements `IGazeInteractable` and registers itself in `GazeRegistry.Active` on `OnEnable` / unregisters on `OnDisable`.
- `GazeLocomotion.FindNearestInteractableInCone()` iterates the registry each Update and picks the closest **available** one within `maxDist=8m, maxAngle=90°` from camera forward. It calls `OnGazeEnter`/`OnGazeExit` only (highlight) — the actual grab/release is owned by `GrabSystem`.
- **Strict gaze:** `IngredientInteractable.IsGazeAvailable` returns `true` **only when** its `ingredientName` equals the current step's `requiredIngredient`. This prevents accidentally grabbing the wrong ingredient (e.g. SoySauce when the step calls for Pan).

For UI buttons (MainMenu only), gaze detection routes through Unity's `EventSystem.RaycastAll` — see `Reticle.UIRaycastForGazeButton` and `GazeLocomotion.UIRaycastForGazeButton`.

### Carry / release model — `GrabSystem` is the single authority
There is **one held item at a time** (one hand). The old `IngredientInteractable.InteractSequence` coroutine and the gaze-time `Interact()` auto-add path are **gone**; ingredients/knives are now passive markers — the GrabSystem moves them.

**GRAB button** (`grabKeys`: `Return`, `KeypadEnter`, `Space`, `E`, `G`, `Mouse0`, `JoystickButton0`):
- Hands empty → pick the nearest `IsGazeGrabbable` `IGazeInteractable` (knife/sandok/ingredient) **inside the grab cone** (`GrabSystem.grabRange = 8 m`, `grabAngle = 28°` half-angle). **The angle was 90° (whole forward hemisphere)** which grabbed the one required item even when the player wasn't looking at it ("kusang nakukuha ung chicken kahit hindi nakaharap") — tightened to 28° so you must roughly FACE the item; `GazeLocomotion`'s highlight/label cone matches at 28°. The candidate is chosen by `transform.position`, **not collider size** (the ingredient colliders are all small/normal — never blame the collider for wrong grabs). It is reparented to `HandController.handAttachPoint`, `HandController.SetGrab(1f)` closes the fist, and the held pose (`heldLocalPos`/`heldLocalEuler`) is applied each Update.
- Already holding something → **release**. The release destination is context-sensitive:
  - Holding **knife** → restored to its original parent/transform (auto-restored anyway when the Cut phase ends, via `KnifeGrabbable.Update`).
  - Holding **cut-target ingredient** + at the board → placed on `CuttingStation.BoardSlot` (via `OnIngredientPlaced`).
  - Holding **add-target ingredient** + at the pot → `RecipeManager.TryAddIngredient(...)`. If correct and `consumeOnUse`, the GameObject is hidden.
  - Otherwise → fly back to the captured `HomePos` (`IngredientInteractable.ReturnHome`).

**CHOP/POUR button** (`chopKeys`: `F` + the platform's "C" gamepad button — see "Platform-aware controller mapping"). Context-sensitive:
- Holding knife + Cut step → `CuttingStation.DoChop()` (one chop).
- Holding bottle (Measure target) + at the pot → `RecipeManager.TryPour(...)` + bottle tilt animation. When the step completes, the bottle is force-returned home (no need to release manually).
- Holding knife + Stir step + near the pot → consumed by `StirStation.Update` (held-button check via `GrabSystem.IsActionHeld()`); progress accumulates.

Held-pose for ingredients: a **shared default** lives on static `IngredientInteractable.HeldLocalPos` / `HeldLocalEuler`, but each ingredient can **opt into its own pose** via `useCustomHeldPose` + instance `heldLocalPos` / `heldLocalEuler` (added because bottles/pan sat too high/far in the hand with the one shared pose). `ApplyHeldPose` picks the custom pose when `useCustomHeldPose` is on, else the shared default. The `editPose` checkbox enables live gizmo tweaking in Play mode → it writes the live transform into that ingredient's OWN `heldLocalPos`/`heldLocalEuler`, sets `useCustomHeldPose = true`, and mirrors to `ingredient_pose_<name>.txt`. Workflow to persist: Copy Component in Play → stop → Paste Component Values in edit mode → Save. For multi-instance items (10× Garlic, 7× BayLeaves), set one then `Tools → Monster Chef → Copy Held Pose To Same-Name Ingredients` (`Assets/Editor/CopyIngredientHeldPose.cs`) propagates it to all twins.

### VR hand — `HandController.cs`
- Attached to a `VRHand` GameObject parented to each cooking scene's `CameraRig` (lower-right of view, scale 1.5×).
- Mesh: `Assets/Models/hand/source/Player hand.fbx` (right hand + forearm, 15 finger joints across thumb/index/middle/ring/pinky).
- Material: `Assets/Models/hand/HandWhite.mat` — Standard shader, pure white, **no textures**. The original PBR textures (`Player_hands_BaseColor`, `Player_hands_Normal`, `Player_hands_OcclusionRoughnessMetallic`) are kept on disk but not assigned, because the project wanted a stylized white hand.
- Curl: procedural, no animation clips. Each frame `LateUpdate` rotates joint01/02/03 of each finger around `curlAxis` by `curlPerJoint * currentGrab` degrees. **curlAxis is (-1,0,0) for this specific rig** (curls inward into a fist; (1,0,0) curls the wrong/backward way) — auto-detect is off because it produces unreliable axes on this skeleton (`m_ca01_skeleton`). If a future hand rig curls in the wrong direction, flip the axis sign in the inspector. The hand's local transform + curl axis across all 4 cooking scenes is set by `Assets/Editor/FixHandOrientation.cs` (menu: `Tools → Monster Chef → Fix Hand Orientation (all cooking scenes)`).
- `HandAttachPoint` is a child of `VRHand` (not `hand_R`!) at `localPosition = Vector3.zero`. **Do not parent it to the `hand_R` bone** — that bone's world position resolves to ~(–0.4, –0.5, –2.3) at rest, which is below the floor, and ingredients lerping there become invisible.

### Two first-person arms — `FirstPersonArms.cs` (session 2026-11-07)
The visible hand is now **two realistic arms** (Mixamo "Remy", short-sleeve shirt, `Assets/Models/arms/Remy.fbx` + extracted `Textures/`). Built by `Assets/Editor/BuildFirstPersonArms.cs` (menu: `Tools → Monster Chef → Build First-Person Arms (all cooking scenes)`, idempotent): bakes arms-only skinned meshes into `Assets/Models/arms/Generated/` (skin = Body tris on Arm/ForeArm/Hand bones, sleeve = Tops tris on Arm; weights on any other bone folded into the side's Arm bone so nothing stretches to the unused torso), builds Standard materials (Android 1024 ASTC), adds `CameraRig/FPArms` (scaled 0.53 so the palm = old hand's 0.138 m) and **disables the old hand's SkinnedMeshRenderer**.
- **VRHand is still the gameplay target** — HandController (chop/stir/pour curves) + HandAttachPoint (held items) are untouched. `FirstPersonArms` (`[DefaultExecutionOrder(200)]`, runs after HandController/StirCameraLock) makes the Remy right hand follow it via **2-bone IK** (shoulders pinned at camera-rig `(±0.17,-0.22,-0.06)`), copying the old hand's wrist + finger/side frame so baked grip poses still line up. Finger-curl axes are auto-detected per joint at Awake.
- **Per-tool grips** (`knifeGrip`, `spoonGrip`): while the knife/sandok is held the hand blends to a pose computed from the tool's geometry so the handle crosses the palm and fingers wrap it (curl 0.85). The old hand held the knife with fingers ALONG the blade — the new grip rotates the hand ~90° to a real fist grip.
- **Left arm = visual + support only** (never grabs): mirrored idle pose; **support pose** (palm-down, lower-left — the chop camera is ~1 m from the board, out of arm reach) while holding the knife (`supportWhileChopping`) or sandok (`supportWhileStirring`, rests on the pan rim).
- Re-run the build menu after changing support/grip defaults in code — scene components keep their serialized values otherwise. `HandGhostOnPenetration` still targets the (hidden) old hand.
- **Auto-grip for held items (session 2026-11-10, user: "mali-mali ang pagkakalagay sa kamay"):** every ingredient's `heldLocalPos/Euler` was tuned for the OLD white hand, so items floated in front of the realistic palm. `FirstPersonArms.FitIntoPalm` now overrides the held item's world pose every LateUpdate (after the IK solve) from the item's mesh bounds (`LocalBounds`, rotation frame) and the solved palm (`wrist + F·palm + N·offset`, N = Cross(F,S) palm-inside):
  - **Wrap** (round / bottle / small; `Classify`: long with a ROUND cross-section, or not flat/big) → "handshake" hand frame (`ApplyWorldFrame`: fingers forward, palm toward the view centre, thumb up), long axis across the palm (bottle neck toward the thumb), curl by thickness (egg/bottle ~0.8 … cabbage ~0.4).
  - **Tray** (flat or > 0.22 m: plate, whole chicken, pork/beef, sachet, diced chicken, the served adobo via `AdoboServeToHand.HeldDish`) → palm-UP frame, item on the palm lifted `trayLift` (clears the thumb), curl 0.15.
  - **Handle** (pan) → knife fist frame, handle grip point in the palm, pan kept LEVEL. Handle data (`hasHandle/handlePoint/handleAxis`, `handGrip = Handle`) is baked from the mesh by `Assets/Editor/BakeHandleGrips.cs` (menu `Tools → Monster Chef → Bake Handle Grips (pan)`; also called by `BuildAdoboPrepScene` for Prep_Pan).
  - Knife / sandok (incl. the prep level's plain "Knife"/"Sandok" ingredients) keep their tuned `knifeGrip`/`spoonGrip`. Per-item override: `IngredientInteractable.handGrip` (Auto/Wrap/Tray/Handle/None).
  - World-built hand frames are expressed against `HandController.RestLocalRotation` so the pour/chop swing still tilts the hand + bottle.
- **Upright shoulders:** `uprightShoulders` (default on) — the IK shoulders follow only the head's YAW. Before, looking down (stir/chop POV lock ~37°) swung the rig-space shoulders in front of the face → giant upper arm in view + bent arm while stirring.
- **Stir start/stop easing:** `HandController.StartMotion/StopMotion` blend the loop offset in/out over `motionBlendTime` 0.3 s (stopping the stir used to snap the hand from the 22° dip to rest).
- Test helpers: `GrabSystem.ForceGrab(ing)` / `ForceGrabSpoon(sg)`, `StirStation.DebugSetStirring(bool)`, and `GripTestRunner` (editor-only; grabs a list of items and saves `Temp/grip_<name>.png`).

### Adobo Level 1 — "Preparing the Dish" (`AdoboPrepScene`, session 2026-11-07)
NC II mise-en-place level that runs BEFORE the cooking scene: MainMenu Adobo button (`menumanager.ShowAdobo`) now loads **`AdoboPrepScene`**, whose NEXT LEVEL button loads `AdoboScene`. Built by `Assets/Editor/BuildAdoboPrepScene.cs` (menu: `Tools → Monster Chef → Build Adobo Prep Scene (Level 1)`, confirm dialog) — it **copies AdoboScene** (same kitchen/rig/arms/lens/WebRTC), strips all cooking objects (RecipeManager, GameUI, stations, pot marker, serve, ChopZone, POV anchors, StirCameraLock…), then builds a procedural **REF** (one hinged door, interior light) + base **CABINET** (2 doors) + wall **SHELF**, a **prep area** cloth with 10 slots on the east table, a checklist board on the east wall, a head-locked HUD (TMP *Distance Field Overlay* material so walls never hide it) and a hidden GOOD JOB panel. Re-running overwrites the prep scene (hand edits lost). Materials in `Assets/Materials/Prep/`.
- **No score** (user's choice): the only requirement is all **9** required items on the table — **exactly what AdoboScene uses** (user: "kung ano lang ung nasa adobo scene"): Chicken, Garlic, SoySauce, Vinegar, BayLeaves, Pan, Sandok, Plate, Knife (Onion was removed 2026-11-10). **16 distractors** from the other recipes → "MALI!" message and fly home: Onion, Potato, Carrot, CoconutMilk, TomatoSauce, Pork (`pork_chop.glb`), Beef (`beef steak.glb`), BellPepper/Chili/Cabbage/Squash (from `Vegetable Pack.fbx` via `VegPack()` — its embedded materials import WHITE, so `VegMaterial()` builds `Materials/Prep/Veg_*` from `Assets/game-ready-fruit-vegetable-asset-pack/textures/*_Albedo/_Normal`), Egg, SaltPepper, CurryPowder (jar), LiverSpread (can), SinigangMix (sachet). Any order.
- **Medium-compact room (2026-11-10):** `ApplyPrepLayout()` turns the copied large template into **6×5 m** (z −1.5..3.5): south wall/door at z −1.5, east table + TableTop shortened, lights moved, window moved to the west wall at z ≈ 1.25, cabinet + shelf at `CAB_Z = −0.55`, prep cloth + checklist board at `PREP_ZONE_Z = 0.55`, anything left south of the wall removed, **player starts at (0, ·, 0.3)** facing the stove. Fridge/cabinet/table are ~2.5–3.5 m from the start.
- **HUD card only for messages (2026-11-10, user: "natatakpan ang screen, may listahan naman sa pader"):** `Prep_HUD` is hidden by default and only shown while `PrepLevelManager.Feedback()` has a message (intro 5 s, MALI! 3.5 s, TAMA! 2.5 s, GOOD JOB 2.5 s); `defaultHint` is no longer displayed. The wall checklist is the permanent list.
- **Crouch at the cabinet + fridge:** `PrepContainerDoor.crouchWhenOpen` + per-door `crouchAmount` (cabinet 0.45 m → eye 1.10; fridge 0.30 m → eye 1.25, its top shelf is at chest height) → `PrepLevelManager.LateUpdate` lowers `CameraRig.localPosition` (SmoothDamp) while the player is within `crouchRange` 1.8 m of an OPEN container; stands up when it's closed or the player walks away (verified: walking away with the fridge still open → back to 1.55).
- **Piles ("umpok"):** `Pile()` adds decorative copies (no collider / IngredientInteractable) behind the grabbable Garlic (×3), Onion (×3) and Egg (×5) in the fridge.
- **Readability (2026-11-10):** `Prep_HUD` rebuilt like the AdoboScene pop-up — 780×270, title 50 / feedback 42 BOLD autosize, placed with `AddSafetySystem.PlaceHud(c, 0.17, −14)` (1.5 m, TOP of the view, no longer over the hands) and hidden while the Safety Briefing is up (`PrepLevelManager.Start`). Checklist board scale 0.0014 (was 0.001) + bold; complete panel 0.0012 (was 0.0009); Safety Briefing 0.00145 (was 0.001) with bold body autosize 28–40 in a 580-high box (ends above the Note). `IngredientHoverLabel.worldHeight` 0.06 → 0.085 + bold (all scenes). Knife/sandok here are plain `IngredientInteractable`s (named "Knife"/"Sandok") carrying their baked held poses, not Knife/SpoonGrabbable.
- `PrepLevelManager.cs` (static `Active`) owns the checklist/HUD/completion; `PrepContainerDoor.cs` = hinged ref/cabinet (label-only `IGazeInteractable`; GRAB with nothing grabbable in the cone toggles the door you look at via `PrepContainerDoor.TryToggleInView`). Items parented under a container are hidden from gaze/grab until it is open (`IsAccessible`).
- Core hooks (no effect in other scenes because `PrepLevelManager.Active == null`): `IngredientInteractable.IsGazeVisible/IsGazeGrabbable` prep branches; `GrabSystem.TryGrab` door fallback; `GrabSystem.Release` → `PrepLevelManager.TryPlace` when `PlayerAtTable`.
- Onion/potato/carrot/gata are simple primitive models (no FBX in the project) — swap for real models later.

### Sinigang (Level 1 prep + Level 2 cooking) — sessions 2026-11-15 → 2026-11-19, branch `nightly/sinigang`
Second full recipe, built the same way as Adobo. Both scenes are **builder output** — edit the builders, never the scenes.
- **`SinigangScene`** = `Assets/Editor/BuildSinigangScene.cs` (menu `Tools → Monster Chef → Sinigang → Build Sinigang Scene (S3)`). Re-creates the scene from the compact, themed **AdoboScene** every run (same room, rig, arms, lens, WebRTC, safety, score HUD, stations), removes the Adobo ingredients and puts the Sinigang ones on the freed spots. Recipe = `RecipeManager.SinigangSteps` (14 steps: Cut Onion/Tomato/Radish → Add Water/Pork/Onion/Tomato → Cook → Add SinigangMix/Radish/Kangkong → Measure Patis → Stir → Serve).
  - Props come from `Assets/Editor/SinigangProps.cs` (procedural, saved under `Assets/Models/Generated/Sinigang/`). **Kaldero** is a lathed, double-sided pot on the front-left burner and replaces the frying pan; the stir centre, `CookingPot_Active`, StirPovAnchor and the pot contents follow it. There is also a **pitcher** with a loop handle (vertical-handle grip, `IngredientInteractable.handleVertical`) and a sinigang **bowl** for serve-to-hand (`AdoboServeToHand.serveRecipe = "Sinigang"`; the dish is only handed over once the hand is EMPTY, else the sandok-release press also placed it).
  - **Planar slices** for Onion (4), Tomato (4) and Radish (6) (`AddPlanarSlices`). The radish is split from `Daikonleavs.fbx` into body + simplified leaves, and `SlicedIngredient.hideOnFirstCut` hides the leaves on the first cut. Grip bounds use only the `wholeRenderer` (else the leaves made the radish float in the palm).
  - **Pot contents** (`SinigangPotDressing`): pinkish pork cubes, tomato wedges, radish rounds and kangkong leaves in the sour broth. The original Adobo pale ellipsoids looked like eggs.
  - Small-item chop tuning: `StirCameraLock.smallChopSide`, `FirstPersonArms.knifeCutTowardTip/smallHoldGap/smallHoldBack` are set only in this scene; Adobo keeps 0/defaults.
- **`SinigangPrepScene`** = `Assets/Editor/BuildSinigangPrepScene.cs` (menu `…→ Sinigang → Build Sinigang Prep Scene (Level 1)`). Starts from the **built AdoboPrepScene**, so rebuild Adobo prep first if its builder changed. It has 12 required items (Pork, Onion, Tomato, Radish, Kangkong, SinigangMix, Patis, Water, Pot, Sandok, Bowl, Knife) + Adobo/Curry/Kaldereta distractors, a 2×6 slot cloth, and a **2-column checklist board** (`PrepLevelManager.checklistText2`, 1300 wide, 42 bold, no auto-shrink). MainMenu Sinigang → SinigangPrepScene → NEXT LEVEL → SinigangScene.
- **Safety pop-up before the chop close-up** (Niel's choice, both recipes): `StirCameraLock` keeps the normal view while `SafetyMonitor.IsPopupShowing` after the knife is grabbed, then leans in. `ChopReady` also blocks chopping until then. Once engaged, later pop-ups (e.g. no-wash penalty) don't kick the camera out.
- **The press that ends a hold doesn't grab:** `GrabSystem` ignores the GRAB press on the frame `serveHoldActive` turns off (dish placed, briefing closed…). Before this fix, setting the sinigang bowl down next to the board also grabbed the knife, which locked the camera to the chop POV and tilted the result card.
- **GOOD JOB panel (both prep scenes)** uses `UI_Overlay` on its images. It spawns 1.5 m ahead, often inside the checklist wall, so before the fix only its overlay text showed.
- **`ReadableWorldText`** keeps diegetic hints ("Bring the Onion…", "Kunin ang SANDOK") at a constant angular size.
- **Tests (run them after any change, through the open Editor via MCP):**
  - `PlaythroughTest.Run("Assets/Scenes/SinigangScene.unity" | "…/AdoboScene.unity", true)` → `TestReports/PlaythroughTest/` (`result.json`, numbered shots, `labels.txt`, `report.html`). PASS = 100/3★/0 errors (correct run) and 75/1★/3 errors (forgot everything).
  - `PrepTest.RunSinigang()` / `PrepTest.RunAdobo()` → `TestReports/PrepTest/` (12/12, 9/9, 3/3 distractors MALI).
  - `UIParityCheck` → Sinigang vs Adobo HUD/pop-up/label settings.
  - `HandPoseReport.RunSinigang()` → `TestReports/HandPose/`.
- **Driving the Editor over MCP — gotchas:**
  - Never `AssetDatabase.Refresh()` directly inside `Unity_RunCommand` (it hung the Editor). Use `EditorApplication.delayCall += () => AssetDatabase.Refresh();`.
  - **A locked Windows screen pauses Unity** (play-mode tests stop mid-run and resume after unlock).
  - After a Safe-Mode restart, unity-mcp can list 0 tools until it is reconnected in `/mcp`.
  - **Only ONE loop session may drive the repo/Editor at a time.** On 2026-11-23 two nightly sessions fired together. The second one saw `isPlaying == true` (the first one's test), and its §6 `git checkout main` deleted the branch-only files (CurryPrepScene, …) out from under the open Editor. If scenes/scripts suddenly go missing, check `git reflog` and `git checkout nightly/sinigang`, then Refresh.

### Curry (Level 1 prep + Level 2 cooking) — 2026-11-19 → 2026-11-23, branch `nightly/sinigang`
Third recipe, built like Sinigang. Both scenes are **builder output**.
- **`CurryScene`** = `Assets/Editor/BuildCurryScene.cs` (menu `Tools → Monster Chef → Curry → Build Curry Scene (C3)`). Copies AdoboScene and keeps the PAN as the vessel. Recipe = `RecipeManager.CurrySteps` (17 steps):
  - Cut Chicken ×9, Garlic ×6, Onion, Potato, Carrot ×4
  - Add Garlic, Onion, Chicken → Measure Patis → Add CurryPowder, CoconutMilk, Potato, Carrot → Cook 12 s → Add BellPepper → Stir → Serve on a plate
  - Props come from `Assets/Editor/CurryProps.cs`; the cooked `CurryPlate()` prefabs are in `Assets/Models/Placeholders/Curry_*`.
  - Planar slices for Onion/Potato/Carrot. The carrot has `handGrip = Wrap` (Auto made it a Tray).
  - The minced garlic heap is moved off the board, so the board stays clear for the later cuts.
- **`CurryPrepScene`** = `Assets/Editor/BuildCurryPrepScene.cs`. It starts from the built AdoboPrepScene and needs 13 items (2×7 slots, 2-column checklist, Patis on the shelf). The flow is MainMenu Curry → CurryPrepScene → NEXT LEVEL → CurryScene.
- **Prep GOOD JOB panel (all 3 prep scenes):** when it opens, `PrepLevelManager.Complete` hides the HUD card AND the wall checklist board. Same dark/gold style, so the two overlapped became unreadable. `BuildAdoboPrepScene.BuildCompletePanel` uses an autosized 36–44 message and a short "Level 1 [OK] >> Level 2" line. Rebuild order after changing it: Adobo prep → Sinigang prep → Curry prep.
- **Tests:**
  - `PlaythroughTest.Run("Assets/Scenes/CurryScene.unity", true)`, expecting 100/3★/0 and 75/1★/3.
  - `PrepTest.RunCurry()` → 13/13. It includes a "GOOD JOB panel (malapit, 1.5 m)" shot at the real spawn distance.
  - `UIParityCheck` (Curry menu) and `HandPoseReport.RunCurry()`.

### Kaldereta (Level 1 prep + Level 2 cooking) — 2026-11-23 → 2026-11-24, branch `nightly/sinigang`
Fourth recipe, built like Sinigang/Curry. Both scenes are **builder output**.
- **`KalderetaScene`** = `Assets/Editor/KalderetaSceneBuilder.cs` (class `BuildKalderetaScene`, menu `Tools → Monster Chef → Kaldereta → Build Kaldereta Scene (K3)`; the file was renamed because Unity would not recompile the old name). Copies AdoboScene, **KALDERO** is the vessel (like Sinigang). Recipe = `RecipeManager.KalderetaSteps` (17 steps): Cut Beef ×6, Garlic ×6, Onion, Potato, Carrot ×4 → Add Garlic, Onion, Beef, TomatoSauce, Water → Cook 12 s → Add Potato, Carrot, LiverSpread, BellPepper → Stir → Serve on a plate.
  - Props: `Assets/Editor/KalderetaProps.cs` (`beef steak.glb` re-saved readable, TomatoSauce/LiverSpread cans, Sinigang pitcher, cooked `KalderetaPlate`); prefabs `Assets/Models/Placeholders/Kaldereta_*`.
  - Beef slices: `BeefSlabs()` turns the planar-slice spheres into flat slabs with a window of the steak's own marbled texture (`Materials/Kaldereta/BeefCut.mat`) — the spheres read as "hotdogs", plain red as "red blocks".
- **`KalderetaPrepScene`** = `Assets/Editor/KalderetaPrepBuilder.cs` (class `BuildKalderetaPrepScene`): 13 required items (incl. Water), Beef/Chili fridge spots swapped (Chili above Beef made GRAB pick the Chili). MainMenu Kaldereta → KalderetaPrepScene → NEXT LEVEL → KalderetaScene.
- **`StirCameraLock` now restores the rig** (2026-11-24, shared): it writes the CameraRig WORLD pose while a knife/sandok is held; before, it never undid that on release, so the head stayed ~1 m from the body at the POV-anchor height (Kaldereta: the dish was set down outside the north wall). It now remembers the free `localPosition`, undoes each frame's override, and blends back out on release.
- **Tests:** `PlaythroughTest.Run("Assets/Scenes/KalderetaScene.unity", true)` (100/3★/0, 75/1★/3), `PrepTest.RunKaldereta()` (13/13), `HandPoseReport.RunKaldereta()`, `UIParityCheck` (Kaldereta menu). Shots: `TestReports/Kaldereta/`.

### Kitchen safety (Adobo) — `SafetyMonitor` / `SafetyStation` / `SafetyBriefing` (session 2026-11-07)
NC II "Follow workplace safety and hygiene procedures". Installed by `Assets/Editor/AddSafetySystem.cs` (menu: `Tools → Monster Chef → Add Safety System (Adobo prep + cooking)`, confirm dialog) — it installs the cooking side into **AdoboScene** and then **re-runs `BuildAdoboPrepScene.Build()`** (which strips every `Safety_*` root / `SafetyMonitor` / `CameraRig/Safety_HUD` copied from AdoboScene, disables `StoveFlame` in prep, and calls `AddSafetySystem.BuildBriefing`).
- **Prep scene:** `Safety_Briefing` world panel "! KALIGTASAN SA KUSINA !" (gas, apoy, kutsilyo, kalinisan, mainit na gamit). `SafetyBriefing` blocks GrabSystem (`serveHoldActive`) while shown, reveals the NAIINTINDIHAN KO gaze button after `minReadSeconds` (6), lazily follows the view; `PrepLevelManager.Start` waits for `SafetyBriefing.IsShowing == false` before its intro.
- **AdoboScene:** procedural `Safety_Sink` (west wall, z≈1.0) and `Safety_GasKnob` (stove front, (pan.x, 0.90, 2.19), red indicator). Both are `SafetyStation` (label-only gaze) used with the **ACTION/C button** (`GrabSystem.ActionButtonPressed()`), NOT B — B is owned by `AdoboServeToHand` while the dish is in hand, and the gas must be turned off during Serve. `SafetyMonitor` keeps the flame OFF until the first non-Cut step (auto-ignite + pop-up), shows head-locked pop-ups (`CameraRig/Safety_HUD`, queue, overlay font) for knife / raw chicken / fire, and applies penalties via **`RecipeManager.ApplySafetyPenalty`** (score + errorCount, so stars drop too):
  - **−10** first chop without washing at the sink (`CuttingStation.DoChop` → `SafetyMonitor.NotifyChop()`, once)
  - **−5** away > 3 m from `CookingPot_Active` for `awayGrace` (2 s) continuously during the **Cook** step (once)
  - **−10** recipe completed with the gas still on (`RecipeManager.ShowCompletion` calls `SafetyMonitor.OnBeforeCompletion` BEFORE stars/logging)
  - The knob refuses while Cook isn't done ("Hintayin munang maluto").
- Verified in Play mode: all-forgotten run = 75 / 1 star; correct run (wash, stay, gas off) = 100 / 3 stars.
- **Hand-washing animation (session 2026-11-08):** C at the sink runs `SafetyMonitor.WashRoutine` (~3 s, `washSeconds`): grab + walk locked, camera blends (`LateUpdate` override of `CameraRig`) to a lean-over POV `basin + front*0.30 + up*0.45`, water particles loop, `Safety_Sink/BasinInside` (`sinkBasin`) lerps to `waterColor` + gloss 0.95 and **stays blue**, then everything restores and `handsWashed = true`. Both arms rub palm-to-palm in the water via `FirstPersonArms.washWeight/washCenter` (`BlendWash`); while washing the IK shoulders become **upright relative to the wash camera** (`WashShoulder`: −0.25 up, −0.15 back, ±0.17) — the default rig shoulders are rotated by the 58° camera pitch and leave the sleeves floating in view / arms out of reach (0.563 m). The pop-up canvas is pulled to half distance/half scale during the wash (else it sinks into the basin), and the sink's hover label is hidden (`SafetyStation.IsGazeVisible` false while `IsWashing`).

### Kitchen theme + Score HUD (Adobo) — `ApplyKitchenTheme.cs` / `ScoreHUD.cs` (session 2026-11-08)
Bright warm "realistic kitchen" look requested by the user (reference: Monster Chef gameplay mock with score at the top). Menu `Tools → Monster Chef → Apply Kitchen Theme (Adobo prep + cooking)` themes **AdoboScene** then re-runs `BuildAdoboPrepScene.Build()` (prep copies the themed kitchen).
- **Textures:** CC0 Poly Haven 1K JPGs in `Assets/Textures/Kitchen/` (laminate_floor_02, beige_wall_001, kitchen_wood, marble_01, long_white_tiles; diff + nor_gl; importer sets NormalMap / 1024 / Android ASTC 6x6). Materials in `Assets/Materials/Kitchen/` (`K_*`), tiling set per surface because all room pieces are scaled Unity cubes (UVs 0–1 per face). Also retextures the shared `Materials/Prep/CabinetWood|CabinetWoodDk|Countertop` (used by prep cabinet/shelf and the safety sink) — `BuildAdoboPrepScene.Mat()` now leaves the colour alone when a material has a texture, so rebuilds don't re-tint them brown.
- **Added geometry** (`Theme_Kitchen` root, idempotent): marble tops on the stove counter (top stays y=1.00) and the long east table, white tile backsplash, 4-door upper cabinets on the north wall (x −2.15..0.55), steel range hood over the stove, daylight window (emissive pane) on the west wall at z≈−2.1. **Lighting:** Trilight ambient (warm), ceiling lights 1.35 / range 6.5, directional 0.75, emissive lamp material.
- **HUD:** the wall `GameUI` step board is **SetActive(false)** (kept, not deleted — the tutorial will replace it; this also hides Settings/Restart during play). `CameraRig/Score_HUD` = head-locked top-centre "SCORE 100" pill (`ScoreHUD`, flashes red + floating "-10" on deductions). `Score_ResultCard` = world card spawned in front of the player at completion (`RecipeManager.IsComplete`): "ADOBO COMPLETE!", score, stars, errors, **BACK TO MENU** gaze button (loads `MainMenu`). `Safety_HUD` sits under the pill. **Readability pass (session 2026-11-08):** both head-locked HUDs use `AddSafetySystem.HUD_SCALE = 0.00085` at the 0.62 m-equivalent (was 0.0005 — unreadable on small phones in the VR box; actually placed at 1.5 m via `PlaceHud`, see "HUD depth" under Cardboard lens): Score pill canvas 480×200 at y=0.25 (text 58 bold, white + gold number), Safety pop-up 780×300 at y=0.10 (title 58 autosize 28–58 NoWrap, body 44 BOLD white autosize 34–44, 0.97-opaque BG), `popupSeconds = 6`. Rebuild only the HUDs with menu `Tools → Monster Chef → Rebuild Adobo HUD (bigger text)` (`AddSafetySystem.BuildSafetyHud` + `ApplyKitchenTheme.RebuildScoreHud`). Judge size in the VR (lens) view, not laptop mode — laptop mode's wide 90° view makes it look smaller than on the phone. New `RecipeManager` read-only props: `Score`, `ErrorCount`, `IsComplete`, `Stars`. The prep builder strips `Score_HUD` / `Score_ResultCard` (prep has no score).
- Known leftovers: AdoboScene has **two RecipeManagers** (player + `GameManager`, the latter has no UI refs) — everything uses `FindFirstObjectByType`, which has resolved to the player's one so far; the diegetic CuttingStation hint ("Bring the Chicken to the board") and CookTimer "SIMMERING" labels still show.

### Compact AdoboScene kitchen (less walking) — `CompactAdoboKitchen.cs` (session 2026-11-08)
User wanted cooking in AdoboScene to need little walking, while the prep level keeps a walk-around kitchen. Menu `Tools → Monster Chef → Make AdoboScene Compact (less walking)`.
- **Two layouts.** Before compacting, the large kitchen is snapshotted ONCE to **`Assets/Scenes/Templates/AdoboKitchen_Large.unity`** (not in Build Settings). `BuildAdoboPrepScene` now copies **that template** (falls back to AdoboScene if it doesn't exist), so the prep scene stays 6×7 m. Changes meant for both kitchens (e.g. rig/arms) must now also reach the template — `ApplyKitchenTheme` menu themes both; anything else has to be applied to the template too.
- **Compact AdoboScene:** south wall + door at z = −0.2 (room depth 7 → 3.7 m; floor/ceiling/side walls resized), long east table shortened to z −0.15..3.43 and every object on it (bounds centre x 1.85–3.0, y 0.7–1.4) shifted **+1.4 m in z** towards the stove, sink + window above it at z = 1.4, ceiling lights moved inside, **player starts at (0.3, 0.05, 1.0)** facing the counter. From the start: board 2.0 m, pot 1.9 m, soy 2.5 m, garlic 2.3 m, sink 3.0 m (all inside the 8 m grab range).
- **Idempotent:** absolute placements re-apply every run; the relative +1.4 m shift and player move are guarded by a root marker **`Layout_Compact`**. `ApplyKitchenTheme.Apply()` and `AddSafetySystem.InstallCooking()` call `CompactAdoboKitchen.ApplyLayout()` when the marker exists, so re-running them keeps the compact geometry (their `TableTop` / `Window` / `Safety_Sink` get re-positioned).
- **Pan re-pivot:** the `Pan` IngredientInteractable root sat at (−2.61, 0.97, −1.03) while its visual (`Cube.003`) is on the stove at (0.78, 1.16, 2.51); the root is now moved onto the visual (children keep world pose) so gaze/grab/labels aren't pointing outside the smaller room.

### Laptop test mode — `LaptopControls.cs` (session 2026-11-08, EDITOR ONLY)
Mouse + keyboard controls so the user can reproduce phone issues on the laptop in **Unity Play mode**. The whole class body is inside `#if UNITY_EDITOR` → **not compiled into the APK**; phone/gamepad/gyro code is untouched. Self-installs via `[RuntimeInitializeOnLoadMethod]` (`[LaptopControls]` DontDestroyOnLoad GO, rebinds on every `sceneLoaded`); active only in scenes with a `HeadTracking`/`CameraRig` + `VRStereoRig` (not LoginScene).
- **Mouse** = look (writes `CameraRig.localRotation`; gyro does nothing in the editor), **Left-click** = GRAB (already in `GrabSystem.grabKeys`; also presses gaze buttons via `GazeButton`'s `Mouse0`), **Right-click / F** = ACTION (appends `KeyCode.Mouse1` to `GrabSystem.chopKeys` at runtime, so chop/pour/stir/sink/gas all work), **WASD** = walk through `HoldToWalk.CollideAndSlide`, **Esc** frees the cursor (click to recapture), **F1** toggles laptop mode.
- ON = single full-screen view: disables `CardboardLensView` (its teardown restores plain cameras), forces LeftEye rect (0,0,1,1) each LateUpdate and disables RightEye. OFF restores RightEye, `VRStereoRig.Apply()` and re-enables the lens view. Same tool locks as the phone (no look/walk while holding knife/sandok). OnGUI hint bar top-left + centre dot.

### Pre-cut chunk reveal — `SlicedIngredient.cs`
The Cut step does NOT slice meshes at runtime. Instead, the Chicken / Garlic ingredient GameObjects each have a `_SlicedChunks` child container holding the pre-cut chunks (from Blender), and a `SlicedIngredient` component that reveals them one wave per chop.
- **Chicken** — `Mode.Chunks` + carve, using the user's **AI cut-up chicken parts** (`Assets/Models/chicken_parts_ai.fbx` — 9 realistic drumstick/wing/breast parts), textured `ChickenPartsAI_Mat` (real raw-chicken photo `AdoboTex/chickenparts_basecolor.jpg` + normal). **Mechanic (what the user wants):** the intact textured `dinde_Low` whole mesh shows; each chop **carves away** one region of the whole mesh (`ChickenCrossSection` shader — the cut region goes invisible / shows red interior, so the whole chicken visibly **reduces** per chop) AND the matching solid AI piece **flies to the serving plate** (`pieceTarget = deep_porcelain_plate`, `keepChunksInPlace = false`, piled via `PopChunk`). By chop 9 the whole mesh is fully carved+disabled and all 9 pieces sit on the plate; `Dice()` makes them the grabbable for the Add step. `clipRadius≈1.2`. The exact plate layout is hand-authored: `SlicedIngredient.pieceOffsets` (indexed to the `chunks` list) holds each piece's landing offset from `pieceTarget`; `PopChunk` flies each piece to `pieceTarget.position + pieceOffsets[i]` (falls back to an auto 3×3 grid if empty). To re-author: arrange the `Diced_Chicken` parts in Play mode, read their world positions, subtract the `ChickenPileSpot` (=`pieceTarget`) position to get offsets, and bake into `pieceOffsets` in edit mode (per-part matched by name). The pile is positioned by moving `ChickenPileSpot` (the whole layout follows since offsets are relative to it). **CurryScene has no `deep_porcelain_plate`** so its `pieceTarget` is null (pieces just drift aside) — set one if Curry needs the fly-to-plate. The `chicken_sliced_equal.fbx` geometric-loaf approach + `EqualSlices` mode are kept in code but unused (the user preferred the realistic AI parts).
- **Garlic** — `Mode.Mince`. The 110 minced bits in `Assets/Models/garlic_minced.fbx` start hidden; each chop reveals ~18 bits, so by chop 6 the full minced pile is on the board (matches the user's reference photo). Mince mode now **also** uses the cross-section carve (`crossSectionShader` assigned + `interiorColor` pale off-white) — one sphere per chop centred on the centroid of the just-revealed batch, so the whole garlic visibly shrinks per chop (gradual disappearance) instead of vanishing all-at-once on the first chop. The diced mince pile position + scale are baked via `SlicedIngredient.dicedGroupWorldPos` / `dicedGroupScale` (applied by `DetachChunksTo`) — these override the default cutting-board placement. AdoboScene has **10** Garlic IngredientInteractables (`Garlic`, `Garlic (1)` … `Garlic (9)`) — when authoring values for garlic you must bake them onto ALL of them, not just the first match.
- `CuttingStation.DoChop()` calls `SlicedIngredient.RevealNext()` if present; otherwise falls back to the legacy `localScale *= 0.88f` shrink + cube-primitive dice (so untouched ingredients still work).
- `CuttingStation.Dice()` transfers the chunks under the new `Diced_<Name>` group via `DetachChunksTo()` so they persist on the board after the original whole-ingredient GO is disabled.
- Editor script: `Assets/Editor/BuildSlicedIngredients.cs` (menu: `Tools → Monster Chef → Build Sliced Ingredients (all cooking scenes)`). Idempotent — removes `_SlicedChunks` and rebuilds. Auto-fits the assembled chunks to a target world size (chicken 0.20 m, garlic 0.08 m) regardless of source-FBX units. **Has a confirmation dialog** (it was triggered by accident before) and re-wires the carve shader on Chunks-mode ingredients. **NOTE:** this still builds the chicken in the **old `Chunks`** mode — the current **`EqualSlices`** chicken was set up separately (see Chicken bullet); re-running this menu would revert the chicken to chunks. The garlic Mince path is unaffected.

#### PLANAR knife cut (session 2026-11-10 — supersedes the sphere carve below)
User: "ayoko yung may butas, gusto ko parang hiniwa talaga". The sphere carve showed see-through holes (the chicken model's bottom is OPEN → the white board showed through). Now `ChickenCrossSection.shader` takes up to 4 object-space **planes** (`_ClipPlanes[i] = (n, d)`, discards BOTH faces where `dot(n,p) > d`) and `SlicedIngredient` (Chunks + Mince, i.e. chicken AND garlic) moves ONE plane `1/N` of the way per chop (`AdvanceCut`):
- **Cut direction from the player's view** (`ChooseCutAxisFromView`, before the first slice): plane normal = camera-right turned `cutDiagonal` 35° toward the front → slices go right→left, the blade (which lies in the plane) points forward-left, knife hand back-right.
- **Cap:** `BuildCap` intersects the mesh triangles with the plane, takes the 2D convex hull and draws a flat `CutCap` mesh (Standard, `interiorColor`) on the cut → solid meat face, no holes. Needs the whole meshes **CPU-readable** (`Models/chicken.fbx`, `Garlic.fbx`, `Vegetable Pack.fbx` importers set `isReadable = true`).
- Each chicken piece starts at the slab just cut off, then flies to the plate (`PopChunk`). `NextCutWorld()` exposes the next cut line for the knife hand.
- **Knife over the cut line** (`FirstPersonArms.KnifeOverCutLine`): while chopping, VRHand is moved/rotated so the blade lies in the next cut plane, edge down, `knifeHover` 7 cm above (HandController's chop swing is kept on top). The AdoboScene knife model is 0.61 m → `KnifeGrabbable.sizeMultiplier = 0.556` (≈0.34 m held); the prep knife is scaled to 0.34 m in `BuildAdoboPrepScene`.
- **Close-up while cutting** (`StirCameraLock.CloseChopPose`): the chop POV leans over the item on the board (big: 0.38 back / 0.45 up; small < 12 cm like garlic: 0.34 / 0.40 = zoom), framed ONCE per item (no drift as it shrinks).
- **Left hand** (`FirstPersonArms.LeftWorldTarget`): with the knife held it rests palm-down (claw curl 0.55) on the far-left of the food (garlic: steadies it from the left side); with the sandok held it **grips the pan handle** (baked `handlePoint/handleAxis`, palm on top, curl 0.8).
- **Arm-bug pass (2026-11-10, user screenshots):** (1) **Look-up spin** — `ComputeBodyFrames`: hands/VRHand are re-expressed in a BODY frame (head yaw + pitch clamped to `handPitchMin..Max` = −5°..75°) and all elbow hints use the yaw-only frame, so looking at the ceiling no longer drags the hands up behind the shoulders. (2) **Knife floating away from the hand** — `ClampReach` pulls any out-of-reach target inside `maxReach` 0.96 × arm length and moves the VRHand with it (tools are its children). (3) **Crossed arms from chop 3** — the left claw hand measures only `SlicedIngredient.wholeRenderer` (the flying cut pieces were dragging it right) and is kept ≥ max(7 cm, 0.75 palm) on the remaining side of `NextCutWorld`. (4) Tool grips (`knifeGrip`/`spoonGrip`/`handleCurl`) curl = 1.0 (full fist; set in all 6 scenes). (5) Safety pop-ups `popupSeconds` 6 → 4 (scene + builder).
- **Hand Pose Report (use after ANY hand/grip/IK change):** menu `Tools → Monster Chef → Hand Pose Report` (`Assets/Editor/HandPoseReport.cs` + editor-only runtime `HandPoseReportRunner.cs`, started through PlayerPrefs `HandPoseReport.Run`). Opens AdoboScene, plays through idle, look-up, holding SoySauce/Vinegar/Garlic/BayLeaves/Chicken/Pan, chicken chop 0/3/6, garlic chop 0/2, sandok + stirring, served dish — one screenshot each into `Temp/HandPose/NN.png` — stops Play, then builds `Temp/HandPose/HandPoseReport.png` (4-column contact sheet, for Claude) and `report.html` (captioned, opened in the browser, for the user). `…(rebuild sheet only)` remakes the sheet from existing shots. Test helpers it uses: `GrabSystem.ForceGrab/ForceGrabKnife/ForceGrabSpoon/ForceRelease`, `StirStation.DebugSetStirring`.
- **MANUAL hand poses — Hand Pose Editor (session 2026-11-10, user: "gusto ko imano mano ung hand at thumb tas ung placement ng ingredients sa hand"):** menu `Tools → Monster Chef → Hand Pose Editor` (`Assets/Editor/HandPoseEditorWindow.cs`), used in PLAY mode (Play AdoboScene / AdoboPrepScene buttons; "Ipahawak" dropdown force-grabs any item). Per held item three independent toggles, each ON = manual, OFF = auto-grip: **KAMAY** (wrist offset pos/euler in the palm frame, applied on top of the auto pose before IK, so chop/pour swings still play), **DALIRI + HINLALAKI** (5 per-finger curls + `thumbOppose` + `thumbCurlScale` → `FirstPersonArms.CurlManual`), **INGREDIENT** (item pose relative to the solved palm frame, overrides `FitIntoPalm`; Scene-view move/rotate gizmo). Knife/sandok = hand + fingers only (their placement is gameplay-owned by the cut line / stir). Stored in **`Assets/Resources/HandPoseLibrary.asset`** (`HandPoseLibrary.cs` ScriptableObject → Play-mode edits persist + ships in the APK, auto-saved on exiting Play). Keys: ingredient name (shared by all same-name twins + both scenes), `Knife (tool)`, `Sandok (tool)`, `AdoboDish`; `Scene/key` = scene-only override (looked up first). "Ibalik sa AUTO" deletes the entry. Runtime API: `FirstPersonArms.PoseKey/PoseItem/PoseIsTool/ManualPose/LastCurl/TryGetPalmFrame`. Right hand only (left still automatic). Ignored while hand-washing.
  - **Niel's manual poses saved 2026-11-11** (8 entries: Knife (tool), Sandok (tool), BayLeaves, Chicken, Garlic, Pan, SoySauce, Vinegar — all hand + fingers manual; only Chicken also has a manual item pose). Backup copy: `HandPoseLibrary_backup.json` (repo root, JsonUtility dump) — if the asset is ever lost/reset, restore with `JsonUtility.FromJsonOverwrite`.
- **Thumb closes:** `Curl()` adds a thumb-base opposition swing (`thumbOppose` 45°, axis auto-detected per arm as the one that brings the thumb tip toward Middle2) + `thumbCurlScale` 0.75, so a gripping hand wraps the thumb over the item.

#### (older) Progressive cross-section carve — `Assets/Shaders/ChickenCrossSection.shader`
The whole chicken mesh used to vanish **all-at-once** on chop #1 (one `MeshRenderer`, so `wholeRenderer.enabled = false` was binary). It now **carves gradually**: a custom Built-in-RP Surface Shader (Standard PBR + `Cull Off`) takes an object-space clip-sphere array (`_ClipCenters[9]`, `_ClipRadii[9]`, `_ClipCount`). Per chop, `SlicedIngredient.AddCarveFor()` pushes one sphere centred on the just-revealed piece — `wholeRenderer.transform.InverseTransformPoint(part.bounds.center)` (NOT `part.transform.position`; all 9 parts share one FBX pivot). The sphere radius is **matched to that piece's own size** (`clipRadius` is a multiplier on the piece radius, default ~1.3, not an absolute value): ~1.0 = the skin hole matches the chunk that fills it (most "solid", least red); higher = a bigger, more dramatic cut that exposes more of the red interior around the piece. `_ClipCount` is a **float** uniform (avoids Unity's int/float property-sheet type conflict). Front faces inside any sphere are **`clip()`-discarded**; **ALL back faces are painted `_InteriorColor`** (raw-meat red ~`0.55,0.12,0.10`, detected via `VFACE`). Back faces are normally occluded by the outer skin, so they only show through a carved hole — making the cut read as solid red meat, not a see-through/transparent void. The whole `MeshRenderer` is only fully disabled on the **last** chop (queue empty). A runtime `Material` instance is created from the shader (the FBX-embedded `lambert1` is never edited); `_Color`/`_MainTex` are copied so the un-carved surface still matches. `clipRadius` (default 0.13 object-space) and `interiorColor` are Inspector-tunable. If `crossSectionShader` is unassigned, `RevealNext()` falls back to the legacy all-or-nothing hide. Wire it without rebuilding chunks via `Tools → Monster Chef → Assign Chicken Cross-Section Shader (all cooking scenes)` (`Assets/Editor/AssignChickenCrossSectionShader.cs`). `OnDrawGizmosSelected` previews the carve spheres in the Scene view. Only `AdoboScene` + `CurryScene` have chicken.

### Whole-hand motion (Chop / Stir / Pour) — curve playback, NOT FBX clips
`HandController` plays three action swings via keyframe **curves transcribed into C#** (the `Motion` structs `Chop`/`Stir`/`Pour`), applied to the **VRHand ROOT** `transform.localRotation` in `LateUpdate`, composed onto `restLocalRot` using **view-space axes** (`AngleAxis` about `Vector3.right/up/forward`). This is a deliberate choice over an Animator + imported FBX clip, for two reasons:
  1. **The knife/bottle is parented to `HandAttachPoint` under the VRHand root, not under `hand_R`.** So the swing MUST rotate the root for the held tool to move with the hand — rotating the `hand_R` bone alone would move only the mesh, leaving the knife floating.
  2. View-axis composition makes the chop read "down" regardless of the twisted rest pose (340.181, 346.930, 71.999) — same technique the original single-pitch chop used.

  The curves were **authored and previewed in Blender** (`bake_hand_anims.py` → `Player_hand_animated.fbx`; preview GIFs via `preview_hand_anims.py` + `make_anim_gifs.py` into `anim_previews/`), approved visually, then copied into `HandController` as `(time, x, y, z)` keys at 30 fps (frame N → (N-1)/30 s). `Player_hand_animated.fbx` is kept in the repo as the design source / future Animator-upgrade path but is **not** referenced by the scenes. The finger curl (Layer 2) is independent — it writes finger-joint local rotations, so a fist holds the knife WHILE the wrist chops.

  Callers: `CuttingStation.DoChop()` → `PlayChop()`; `GrabSystem` pour branch → `PlayPour()` (bottle follows the hand; the old per-bottle `PourTiltAnim` is now only a no-hand fallback); `StirStation.Update` → `PlayStir(bool)` each frame (true while near pot + action held, false otherwise — looping motion). `GrabSystem.Hand` exposes the controller to stations.

### MainMenu button collision proxies
UI button BoxColliders on `RectTransform` GameObjects never register with Unity's physics scene (a known Unity quirk). The fix: per-button child GameObjects under `_ButtonColliders` (a sibling of `MainMenuUI`) each holding a regular Transform + BoxCollider + `ButtonColliderProxy`, which forwards `OnGazeEnter`/`Exit` back to the actual `GazeButton`. `GazeLocomotion` and `Reticle` use `GetComponentInParent<ButtonColliderProxy>()` first, then fall back to `GetComponentInParent<GazeButton>()`.

`MenuManagerGO`'s `menumanager` script had broken `UnityEvent` references on each recipe button — re-link them by setting `m_Target` to the `menumanager` instance and `m_MethodName` to `ShowAdobo`/`ShowSinigang`/`ShowKaldereta`/`ShowCurry`/`ConfirmYes`/`HidePanel`. The serialized fields `confirmPanel` and `confirmText` also tend to lose their refs and must point to the `ConfirmPanel` and `ConfirmText` that live **under MainMenuUI** (not the one under the stray `MenuCanvas`, which should be deleted if present).

### Cooking stations
The recipe's typed steps (Cut/Stir/Cook) are handled by station components that the editor script `Assets/Editor/BuildCookingStations.cs` places in the scene (menu: `Tools → Monster Chef → Build Cooking Stations (current scene)`). All four stations live near the stove/board area and self-arm based on the current `RecipeManager.CurrentStepType`:

- **`CuttingStation.cs`** — anchors a `BoardSlot` over the visible cutting board. Workflow: the player carries the cut-target ingredient and releases it on the board (GrabSystem calls `OnIngredientPlaced`), then carries the knife. Each `DoChop` invocation increments `slices` and shrinks the placed piece. When `slices == requiredQuantity` (default 6), `Dice()` hides the original and spawns N small `Cube` primitives grouped under `Diced_<Name>` — the group becomes a fresh `IngredientInteractable` carrying the same `ingredientName`, so the later Add step picks it up. Spawn location is governed by the source's `dicedReturnsHome` flag (Chicken → its `HomePos`, often where the player has placed a serving plate; Garlic → leave on the board).
- **`KnifeGrabbable.cs`** — the knife as a carryable. When held the GrabSystem keeps it parented to `HandController.handAttachPoint` and applies `heldLocalPos`/`heldLocalEuler`/`sizeMultiplier`/`grip`. The `editPose` Inspector toggle stops auto-posing so the gizmo works, and the live values are also written to `knife_pose.txt` for later baking. When the Cut phase ends, `RestoreHome()` parents the knife back to its original location.
- **`StirStation.cs`** — armed during Stir steps; requires `GrabSystem.PlayerNearPot()` AND `GrabSystem.IsActionHeld()`. Progress accumulates over `RecipeStep.duration` seconds; on completion the step advances.
- **`CookTimer.cs`** — armed during Cook steps; no input needed, just an auto-countdown of `RecipeStep.duration` seconds with a world-space "SIMMERING… Ns left" label.

The pose of the hand/knife is baked across all 4 cooking scenes by `Assets/Editor/FixHandOrientation.cs` (menu: `Tools → Monster Chef → Fix Hand Orientation (all cooking scenes)`).

### Adobo props — stir ladle + finished dish (`BuildAdoboProps.cs`)
AdoboScene-only props placed/wired by `Assets/Editor/BuildAdoboProps.cs` (menu: `Tools → Monster Chef → Build Adobo Props (ladle + finished dish)`). Idempotent (rebuilds `StirLadleRig` + `AdoboServeManager`); auto-fits both source FBX.

- **Stir ladle** (`Assets/Models/ladle.fbx`, steel `LadleSteel_Mat`) — `LadleStirrer.cs` orbits the ladle inside the pot **while the player stirs** (Stir step + `GrabSystem.PlayerNearPot()` + `IsActionHeld()` — same gate as `StirStation`, which it does NOT modify); hidden otherwise. It stirs over the **visible cooking vessel** (`Pan` object, ~(0.77,1.16,2.51)) via a `StirCenter` anchor — NOT the `CookingPot_Active` drop marker (1.23,…) which sits on an empty burner. The hand also still plays its `PlayStir` wrist motion.
- **Finished plated adobo** (`Assets/Models/adobo_plated.fbx`, Tripo model decimated 1.94M→40k tris, textured `AdoboPlated_Mat` from `Assets/Models/AdoboTex/`) — **serve-to-hand flow (`AdoboServeToHand.cs`, session 2026-07-11):** the Cook/simmer step **auto-advances** (`CookTimer` calls `CompleteCurrentStep` — no Next button), and at the final Serve step (`RecipeManager.IsServeStep`, recipe == "Adobo") the dish appears **in the player's hand** (parented to `HandController.handAttachPoint`, held pose tunable). The player then presses the **GRAB button while looking at a table/counter** to set it down (raycast-to-surface, seats bounds-bottom), which calls `RecipeManager.NextStep()` to complete + log the score. While the dish is held, `GrabSystem.serveHoldActive` is set so GrabSystem ignores its own grab/chop input (the serve flow reads `GrabSystem.GrabButtonPressed()`); `RecipeManager.SetInstruction(string)` shows the "dalhin sa lamesa" prompt. The FBX imports on edge → laid flat with −90° X. (The old `AdoboServeReveal.cs` that just popped it onto `deep_porcelain_plate` is superseded but kept in the repo.)
- **Texture gotcha:** the FBX-embedded textures (both props) did **not** auto-link to a usable material on import — the dish rendered plain white. Fix used: copy the basecolor/normal into `Assets/Models/AdoboTex/`, build a Standard material asset, assign it. (Same embedded-texture pitfall could hit future Tripo imports.)

### Platform-aware controller mapping
The same physical button on the RoHS BT gamepad reports **different `KeyCode.JoystickButton*` values on PC vs Android**. Both `HoldToWalk.Awake` and `GrabSystem.Awake` strip joystick entries from their key arrays and re-append the right code for the current `Application.isMobilePlatform`:

| Physical button | PC editor code | Android build code | Used for |
|---|---|---|---|
| A | `JoystickButton4` | `JoystickButton3` | Walk (toggle) |
| B | `JoystickButton0` | `JoystickButton0` | Grab / Release |
| C | `JoystickButton3` | `JoystickButton2` | Chop / Pour / Stir |

The same serialized scene works on both platforms — the per-platform joystick code is injected at runtime, not stored in the asset. Keyboard fallbacks (`C`/`Tab`/`Space`/`F`/etc.) remain in the serialized array.

To discover a new gamepad's mapping, drop `Assets/Scripts/JoystickButtonHUD.cs` on any scene GameObject; it shows the last detected JoystickButton code as an on-screen overlay (handy for Android builds where the editor console isn't visible).

### `CookingPot_Active` is a positional marker, not the visible pot
The pot the player sees on the stove is part of the `GasStove1` FBX model — there is no separate "pot" mesh. `CookingPot_Active` is an empty GameObject used as the world-space anchor for "drop ingredients here" / `GrabSystem.PlayerNearPot()`. It must be manually placed on the stove top (working value: `(1.23, 1.10, 2.70)`); if it ends up at `(0, 0, 0)` or below the floor, the player can never get close enough to drop anything. `GrabSystem.potTransform` should be explicitly bound to this object in the Inspector — the Awake-time fallback `GameObject.Find("CookingPot_Active")` works but is brittle if the marker is renamed.

## Adobo interaction polish (session 2026-07-01 → 2026-07-05)

Big rework of the Adobo chop + stir gameplay loop. Read this before touching any chop/stir/spoon/knife code — a lot of the older docs above describe the **previous** hold-to-stir + auto-orbit-ladle system, which is **superseded** by this section for AdoboScene.

### Stir mechanic — grabbable spoon + click-toggle (`SpoonGrabbable.cs`, `StirStation.cs` rewrite)
Old system: player just stood near pot and **held** the action button, an auto-orbiting `LadleStirrer` did visual work. User rejected that ("pangit ung paghalo nya … kusang humahalo, hindi naka attach sa kamay").

New system:
- **Wooden sandok** (`Assets/Models/wooden_spoon.fbx`, decimated 1.9M→20k tris, `AdoboTex/WoodenSpoon_Mat` basecolor + normal). Placed by `Assets/Editor/AddStirSpoon.cs` on a small holder near the stove. **`renderer.bounds` returns 0 in edit mode before first render** — must use `mesh.bounds.size` for the auto-fit scale, not `CombinedBounds`.
- **`SpoonGrabbable.cs`** — twin of `KnifeGrabbable`. Grab gated by `RecipeManager.CurrentStepType == Stir` (`IsGazeGrabbable => isActiveAndEnabled && StirPhase && !heldBySystem`; note the gaze flags were split into `IsGazeVisible`/`IsGazeGrabbable` — see "Ingredient hover label" below). Baked pose: `heldLocalPos = (-0.036, 0.046, 0.162)`, `heldLocalEuler = (302.09, 180, 171.52)`, `grip = 0.55`. Live values written to `spoon_pose.txt` via `editPose`.
- **`GrabSystem.HoldingSpoon` + `heldSpoon`** field — parallel to `HoldingKnife/heldIng`. TryGrab/Release paths handle spoon reparent to `handAttachPoint`.
- **`StirStation.cs` — CLICK-TOGGLE, not HOLD.** Edge-detect: `actionDown = actionHeld && !prevActionHeld`. 1st click starts stirring, 2nd stops. Progress only accumulates while `stirring` flag is true. Requires `grab.HoldingSpoon` + `PlayerNearPot()`. Guide text (Taglish): "Kunin ang SANDOK" → "CLICK to START stirring" → "STIRRING… CLICK to stop".
- **`LadleStirrer` retained as `SetStirring(bool)`** for the visual — but the ladle prop itself is now hidden in favour of the spoon in the player's hand.

### Circular stir orbit (HandController Layer 1b)
The stir wrist motion (`HandController.PlayStir(bool)`) now also drives a **positional orbit** of the hand root — traces a small horizontal circle while stirring, so the spoon tip sweeps around inside the pot. New fields: `stirOrbitRadius = 0.05f`, `stirOrbitSpeed = 1.0f`, `stirDip = 0.02f`. `restLocalPos` captured in Awake and blended via `stirOrbitBlend` in LateUpdate. Wrist curves shortened (3 keys, ±10° tilt) — the orbit is what sells the motion, not the wrist swing.

### Camera POV lock — `StirCameraLock.cs` (NEW) + `StirPovAnchor` / `ChopPovAnchor`
User's requirement: while holding the spoon (or knife), lock the camera to a specific "look into the pot" (or "look at the board") POV — no gyro wobble, no movement, framed like a cutscene. Earlier attempt to just freeze `HeadTracking` failed because it froze in place instead of snapping to a good angle.

- `StirCameraLock` runs in `LateUpdate` (overrides HeadTracking + HoldToWalk) and picks:
  - `HoldingSpoon` → `povAnchor` (StirPovAnchor)
  - `HoldingKnife && chopPovAnchor != null` → `chopPovAnchor` (ChopPovAnchor)
  - else → free (release blend back to normal)
- SmoothStep blend with `blendTime = 0.25f`. `Vector3.Lerp` + `Quaternion.Slerp` from the current "free" pose to the anchor pose.
- Baked anchor values (AdoboScene root GameObjects):
  - **StirPovAnchor**: pos `(0.9496, 1.8372, 2.0852)`, rot euler `(37.30°, 0, 0)`
  - **ChopPovAnchor**: pos `(-0.98233, 1.72256, 1.85158)`, rot euler `(38.6682°, 0, 0)`
- **How to re-author the POV:** in Play mode, temporarily disable `StirCameraLock`, position the player + head manually with the spoon/knife held, then copy `CameraRig` world position + euler back into the anchor Transform in edit mode.

### Movement + gyro lock while holding tools
When `HoldingSpoon || HoldingKnife`, several inputs freeze so the POV lock isn't fighting anything:

- **`HoldToWalk.cs`** — `Update()` early-returns if either flag is set. Locates `grabSystem = FindFirstObjectByType<GrabSystem>()` in Awake.
- **`HeadTracking.cs`** — new bools `lockWhileHoldingSpoon`, `lockWhileHoldingKnife` (both default `true`). Skips `Input.gyro.attitude` writes when locked.
- **`HandGhostOnPenetration.cs`** — new bools `skipWhileHoldingSpoon`, `skipWhileHoldingKnife` + `ghostingEnabled` master switch. Suppresses the transparency fade while tool is held (the hand shouldn't dim while chopping / stirring — the tool defines the visual).

### Chop cinematic — `ChopCloseUp.cs` (FOV zoom kept, board slide REMOVED)
Older `ChopCloseUp` tilted the camera + slid the cutting board forward on Cut step entry. User rejected the board slide ("alisin mo ung animation non na gagalaw sya"). Current values:
- `boardLocalOffset = Vector3.zero` (no board translation)
- `tiltDegrees = 0f` (no camera tilt — POV lock handles framing instead)
- `closeUpFov = 72f` — cinematic FOV zoom still active on Cut phase enter

Board framing is now owned by `ChopPovAnchor` (via `StirCameraLock`), not `ChopCloseUp`.

### Adobo cooking visual — `AdoboInPot.cs` (NEW) + `AddAdoboInPot.cs`
Runtime pot contents that appear during Cook/Simmer steps in AdoboScene. Editor script: `Tools → Monster Chef → Add Adobo In Pot`.

Contents:
- **Sauce disc** — dark-brown disc scaled to the pot rim, fills the visible pot mouth.
- **Chunks** — a handful of chicken chunk primitives that float slightly.
- **Bay leaves** — small green quads.
- **Steam** — light particle system rising.
- **Boiling bubbles** — 5 small white cubes rise from the sauce with ease-out + wobble + shrink-at-pop, then respawn.

**Bubble scale bug (fixed):** early version wrote `localScale = Vector3.one * visualScale` each frame, which turned the tiny (~2 cm) cubes into 1 m cubes. Fix: capture `bubbleRestScale[i]` in `Awake` and multiply — the visual scale is a fraction of the original baked scale, not absolute.

### Stove fire — `AddStoveFlame.cs` (NEW)
Realistic stove-top flame + burner point light under `GasStove1`. Editor script (menu: `Tools → Monster Chef → Add Stove Flame`) adds a small blue-orange emissive quad + `Light` (`Point`, warm color, low range). Only enabled during Cook step to sell "may apoy na nagluluto".

### Ghost hand on penetration (`HandGhostOnPenetration.cs`)
Fixes the "knife tumatagos sa chicken, mukhang non-solid" complaint. When the held knife/hand penetrates a solid surface (chicken, board, pot), swap the hand's Standard material into **Transparency mode** (blend mode 3, queue 3000) and fade alpha. Restores opaque mode on exit. **Skipped** during Stir/Chop when the tool is held (see toggles above) — the tool + arm should read as solid during the action beats.

### Ingredient hover label — `IngredientHoverLabel.cs`
Singleton world-space TMP canvas that floats a name label above whatever the gaze reticle is on. Auto-billboards yaw-only, positions above `renderer.bounds.max.y + verticalOffset (0.08 m)`. Prettifies `"SoySauce" → "Soy Sauce"` by splitting on internal capitals. **Show/Hide is now driven centrally from `GazeLocomotion.SetTarget`** (not from each `OnGazeEnter`), so every gaze target gets a label uniformly.

**RESOLVED (session 2026-07-05) — labels for ALL, grab still per step.** The old bug (labels only on the currently-required ingredient) is fixed by splitting `IGazeInteractable` gaze detection into **two flags** (the design that was proposed here as the fix direction):

- `IsGazeVisible` — nameable/highlightable **regardless of step**. `GazeLocomotion.FindNearestInteractableInCone()` (and the physics fallback) iterate this, so the hover label + reticle fill fire for *every* ingredient/tool/prop the player looks at.
- `IsGazeGrabbable` — the strict, step-aware pick-up filter. `GrabSystem.TryGrab()` filters on this, so the **per-step grab restriction is unchanged** (only the required ingredient / the knife during Cut / the sandok during Stir can be picked up).
- `GazeDisplayName` — new interface member; the label text each target supplies.

Per-implementer:
- `IngredientInteractable`: `IsGazeVisible = active && !heldBySystem && !placedOnBoard`. `IsGazeGrabbable` is **step-aware** (see "Grab must face the item + wrong-grab scoring" below): **Add/Measure/Cut → ANY ingredient grabbable**, **Stir/Cook → none**. Yellow highlight now only tints the **grabbable** item, while the label names everything.
- `KnifeGrabbable` / `SpoonGrabbable`: `IsGazeVisible = active && !heldBySystem` (labelled "Knife" / "Sandok" whenever out); `IsGazeGrabbable = active && !heldBySystem` too — **both tools are grabbable any time** they're out (chop/stir only *do* something during their own step, so holding a tool early is harmless). Both expose an editable `displayName`.
- **`HoverNameTag.cs` (NEW)** — label-only `IGazeInteractable` for non-grabbable fixtures (`IsGazeGrabbable` always false). Attached to `CookingPot_Active` ("Pot") and the serving plates ("Plate") by `Assets/Editor/AddHoverNameTags.cs` (menu: `Tools → Monster Chef → Add Hover Name Tags (all cooking scenes)`, idempotent). **Only AdoboScene + CurryScene (and the rebuilt SinigangScene, which is copied from AdoboScene) have a `CookingPot_Active` marker; KalderetaScene has neither pot marker nor plate objects**, so they get no fixture tags (their ingredients/tools still label automatically via the interface). The editor script matches `"CookingPot_Active"` exactly + any name containing `"plate"` (so Kaldereta's `Potato` is NOT mistagged).

### Grab must face the item + wrong-grab scoring + ingredient scale (session 2026-07-05)
Three linked fixes after the user reported "kusang nakukuha ang chicken kahit hindi nakaharap", "lumalaki ang ingredient kada grab/ungrab", and "score stuck sa 100".

1. **Grab cone tightened.** `GrabSystem.TryGrab` used an **8 m / 90° half-angle** cone → the one grabbable item was picked even when the player wasn't looking at it. Now `GrabSystem.grabRange = 8`, **`grabAngle = 28°`** (serialized, tunable), and `GazeLocomotion`'s highlight/label cone also = 28°. You must roughly FACE the item. Grab still uses `transform.position`, **not collider size** — the ingredient colliders are all small/normal (Chicken 0.53 m, bottles ~0.1×0.5 m, garlic 0.14 m); never blame the collider for wrong grabs.

2. **Wrong-grab scoring re-enabled + full grab freedom.** `IngredientInteractable.IsGazeGrabbable` used to be *only* the required ingredient, so the player could never add a wrong item → `RecipeManager.TryAddIngredient`/`TryPour`'s **−10 penalty never fired** and the score stayed 100 ("ndi nababawasan score"). Also the user couldn't pick up other items at all ("ayaw ma-grab ang ibang ingredients at tools"). Now: **Add / Measure / Cut → ANY ingredient is grabbable**, and **the knife + sandok are grabbable any time** they're out. Dropping/pouring the wrong ingredient at the pot/bottle deducts −10; during Cut only the cut target actually lands on the board (`CanGoToBoardNow`), everything else flies home. **Stir/Cook take no ingredient.** The tight 28° cone keeps this from causing accidental grabs. (This supersedes the older strict-gaze "only the required ingredient is grabbable" rule.)

3. **Ingredient scale no longer inflates.** The hand attach point is under the **1.5× VRHand**, so `SetParent(hand,false)` at grab then `SetParent(null,true)` at release baked the parent scale into `localScale` **every** cycle → the ingredient grew ×1.5 each grab/ungrab (the giant chicken). Fixed like the knife: `IngredientInteractable` captures `origLocalScale`/`origWorldScale` **once** in Awake; `ApplyHeldPose` pins world size (`localScale = origWorldScale / parent.lossyScale`) while held; `ReturnHome` restores `origLocalScale`. **GOTCHA:** running a grab/ungrab loop in **Play mode with the OLD (pre-fix) code and then a domain reload can persist the inflated scale into the serialized scene** — it happened during testing to Chicken/SoySauce/Pan and had to be restored by hand (Chicken `(1.136,1.098,0.899)`, SoySauce `(16.31,12.96,23.32)`, Pan `(0.295,0.295,0.295)`) + re-save. If ingredients look huge in edit mode, check their `localScale` against these.

### Skip-to-step dev menu tools
Because iterating on Stir/Cut required a full recipe play-through each time, two shortcuts were added:

- `Assets/Editor/SkipToStirTool.cs` — menu `Tools → Monster Chef → Skip To Stir (play)`, shortcut **Ctrl+Alt+S**. Enters Play mode with `Recipe=Adobo`, waits for RecipeManager (survives domain reload via `SessionState`), auto-completes steps until `CurrentStepType == Stir`, teleports `HoldToWalk` to `CookingPot_Active + (0,0,-0.5)` and `LookAt` the pot.
- `Assets/Editor/SkipToCutTool.cs` — menu `Tools → Monster Chef → Skip To Cut (play)`, shortcut **Ctrl+Alt+C**. Same pattern but skips to `Cut` step and positions near `CuttingBoard_low_J`.
- `Assets/Editor/SkipToServeTool.cs` — menu `Tools → Monster Chef → Skip To Serve - Finish (play)`, shortcut **Ctrl+Alt+F**. Skips straight to the **Serve step** (past Stir + Cook waiting) so the plated adobo lands in the hand immediately (`AdoboServeToHand`), and faces the player at a table so they can look + GRAB to set it down.

**Feedback memory:** whenever the user asks for a stir test, auto-invoke SkipToStir immediately — do not make them ask twice ([[stir-test-autoskip]] memory).

### Baked pose values (current — do not lose)
- **Knife held pose (`KnifeGrabbable`):** `heldLocalPos = (-0.006, 0.072, 0.217)`, `heldLocalEuler = (321.978, 120.096, 155.600)`, `grip = 0.423`
- **Spoon held pose (`SpoonGrabbable`):** `heldLocalPos = (-0.036, 0.046, 0.162)`, `heldLocalEuler = (302.09, 180, 171.52)`, `grip = 0.55`
- **Diced garlic pile (`SlicedIngredient.dicedGroupWorldPos/Scale` on all 10 Garlic instances):** worldPos `(-1.05, 1.02, 2.56)`, scale `(0.58, 0.53, 1.04)`
- **StirPovAnchor:** pos `(0.9496, 1.8372, 2.0852)`, euler `(37.30°, 0, 0)`
- **ChopPovAnchor:** pos `(-0.98233, 1.72256, 1.85158)`, euler `(38.6682°, 0, 0)`

### Blender chop-animation workflow (retained for future use)
`bake_hand_anims.py` imports the hand FBX, parents the knife (or bottle) to the `hand_R` bone, poses closed-finger grip, and bakes swing motion → `Player_hand_animated.fbx`. Preview scripts (`preview_hand_anims.py`, `make_anim_gifs.py`) render into `anim_previews/` for approval. Approved curves are **transcribed as `Key(time,x,y,z)` structs into `HandController.cs`** at 30 fps (frame N → (N-1)/30 s). The FBX itself is design source only, **not** referenced by the scenes — the scene runs the C# curves against the root `transform.localRotation` composed onto `restLocalRot` via view-space `AngleAxis` (see original "Whole-hand motion" section above). Current chop curve is deliberately slow-mo (~1.1 s), user preference. Attempting to compose chef's grip fully in headless Blender failed — the reliable path is: user does `editPose` in Unity Play mode → bake the values back into the `KnifeGrabbable` / `SpoonGrabbable` fields.

### New files added this session
`Assets/Scripts/`: `SpoonGrabbable.cs`, `StirCameraLock.cs`, `AdoboInPot.cs`, `IngredientHoverLabel.cs`, `HandGhostOnPenetration.cs`, `ChopZone.cs`, `ChopCloseUp.cs`, `HoverNameTag.cs`, `CardboardLensView.cs`, `AdoboServeToHand.cs`, `FirstPersonArms.cs`, `PrepLevelManager.cs`, `PrepContainerDoor.cs`, `UIBackdropMatch.cs`, `SafetyMonitor.cs`, `SafetyStation.cs`, `SafetyBriefing.cs`, `ScoreHUD.cs`, `LaptopControls.cs`
`Assets/Editor/`: `AddStoveFlame.cs`, `AddAdoboInPot.cs`, `AddStirSpoon.cs`, `SkipToStirTool.cs`, `SkipToCutTool.cs`, `AddHoverNameTags.cs`, `AddCardboardLensView.cs`, `SkipToServeTool.cs`, `BuildFirstPersonArms.cs`, `BuildAdoboPrepScene.cs`, `AddSafetySystem.cs`, `ApplyKitchenTheme.cs`, `CompactAdoboKitchen.cs`, `StyleLoginScene.cs` (LoginScene kitchen background + frosted form; design only)

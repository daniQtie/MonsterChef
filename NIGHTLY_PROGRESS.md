# Nightly Dev Loop — Progress (state file)

> Binabasa ito ng 8 PM loop sa SIMULA ng bawat takbo, at ina-update sa DULO. Ito ang "memory" ng loop
> (hindi ang chat history). Patakaran: tingnan ang `NIGHTLY_LOOP.md`.
> Branch ng trabaho: `nightly/sinigang` (si Niel ang magme-merge sa `main`).

## Kasalukuyang dish: SINIGANG (sunod: Curry → Kaldereta)

### Aprubadong recipe — Sinigang na Baboy (Niel, 2026-11-15)
| # | Type | Ingredient | Dami/Oras |
|---|------|-----------|-----------|
| 1 | Cut | Onion (sibuyas) | x4 |
| 2 | Cut | Tomato (kamatis) | x4 |
| 3 | Cut | Radish (labanos) | x6 |
| 4 | Add | Water (tubig) | |
| 5 | Add | Pork (baboy) | |
| 6 | Add | Onion | (diced) |
| 7 | Add | Tomato | (diced) |
| 8 | Cook | — pakulo | 12 s (bantay sa kalan) |
| 9 | Add | SinigangMix | |
| 10 | Add | Radish | (diced) |
| 11 | Add | Kangkong | |
| 12 | Measure | Patis | 1 tbsp |
| 13 | Stir | — | 3 s |
| 14 | Serve | sinigang sa mangkok (serve-to-hand → ilapag) | |

Safety (pareho sa Adobo): hugas-kamay bago humiwa (−10), huwag iwan ang kalan habang nagluluto (−5),
patayin ang gas bago mag-serve (−10). Inaasahang test: tamang laro 100/3★/0, nakalimutan lahat 75/1★/3.
NOTE: may Cook sa gitna (step 8) — siguraduhing ang gas knob ay papayagan lang patayin pagkatapos ng HULING luto.

### Prep level (Level 1) — kailangang item sa mesa (12)
Pork, Onion, Tomato, Radish, Kangkong, SinigangMix, Patis, Water, Pot (kaldero), Sandok, Bowl (mangkok), Knife.
Distractors: mga sangkap ng Adobo/Curry/Kaldereta (Chicken, SoySauce, Vinegar, BayLeaves, Potato, Carrot,
CoconutMilk, CurryPowder, LiverSpread, TomatoSauce, Beef, BellPepper, Egg …).

### Models
- Meron na: baboy (`Models/pork_chop.glb`, `Models/Meat Raw.glb`), labanos (`Models/Daikonleavs.fbx`), kaldero
  (`Models/CookingPot.fbx`), sandok (`wooden_spoon.fbx`, `ladle.fbx`), mangkok/plato (`deep_porcelain_plate.glb`),
  sili (Vegetable Pack: Red_Pepper), bawang, kutsilyo, cutting board.
- KULANG → PLACEHOLDER muna (papalitan kapag nag-import si Niel): Tomato, Onion, Kangkong, Patis bottle,
  Water pitcher, lutong sinigang sa mangkok. Ilista dito ang bawat placeholder na nagawa + path.
- HUWAG gamitin ang `yandere_simulator_cooking_club_props.glb` (asset ng ibang laro).

## Milestones — SINIGANG (isa o higit bawat gabi, sa pagkakasunod)
- [x] S0. Ihanda ang tools: ilipat ang Hand Pose Report output mula `Temp/HandPose` → `TestReports/HandPose`
      (binubura ng Unity ang Temp pag-quit) + command-line entry na may exit code (gaya ng PlaythroughTest);
      ayusin ang screenshot framing ng PlaythroughTest (hindi tumatapat ang screenshot sa camera na ina-aim).
      DONE kapag: tumatakbo ang Hand Pose Report sa CLI at may screenshots sa TestReports/HandPose; Adobo PlaythroughTest PASS.
- [x] S1. Sinigang recipe (table sa itaas) sa `RecipeManager.SinigangSteps`. DONE: compile OK + Adobo test PASS.
- [x] S2. Placeholder models (6) sa `Assets/Models/Placeholders/` (SinigangProps.cs). DONE.
- [x] S3. `Assets/Editor/BuildSinigangScene.cs` — kopya ng Adobo kitchen, kaldero sa kalan (dating Pan),
      sangkap nakaayos sa mga kilalang spot ng Adobo ingredients. DONE: scene bukas, walang console error.
- [x] S4. Serve-to-hand (ginamit ang existing AdoboServeToHand pattern, pot-contents recolor sa sinigang broth)
      + Cook step sa gitna. DONE: `PlaythroughTest` sa SinigangScene PASS (100/3*/0, 75/1*/3), Adobo PASS pa rin.
      NOTE: bug na natuklasan habang dito: ilang .fbx (hal. CookingPot.fbx) may baked Blender camera/light na
      nag-cause ng extra full-screen render pass (performance) + sumobrang liwanag (puting-puti ang SinigangScene).
      Fixed sa `FixModelImportCameras.cs` (40 models, importCameras+importLights OFF) — dapat patakbuhin din ito
      sa future na i-import na model.
- [x] S5. Kamay: held poses / grips ng mga bagong item, walang kakaibang galaw (pag-ikot, pagtagos, paglutang, crossed arms).
      DONE 2026-11-17 (supervised, Niel): planar slices onion/tomato/radish, radish split (berdeng dahon), kahoy na board,
      totoong kaldero + sandok sa loob, serve-to-hand mangkok, pitsel naka-vertical-handle grip, maliit na gulay kita
      habang hinihiwa, grip bounds = katawan lang (radish hindi na lumulutang), manual poses ni Niel (Knife thumb,
      Sandok, Kangkong, Radish, SinigangMix). Commits 9d36470..6325f3b + ito. Sinigang + Adobo PlaythroughTest PASS.
      POLISH (hindi blocker, para sa huli): daliri ng pitsel hindi pa nakasara sa hawakan (HandPose 05); kangkong
      nasa palad pa (07); medyo natatakpan pa ang labanos habang hinihiwa (14-15).
- [x] S6. Font/readability: lahat ng HUD, pop-up, label, result card, wall checklist — kapareho ng Adobo (laki, bold,
      HUD_DIST 1.5 m, overlay material). DONE: UI parity check (editor menu) walang pagkakaiba vs AdoboScene.
      2026-11-17 run12: `UIParityCheck` (menu Sinigang → UI Parity Check) = PASS (59 props, 0 diff, 0 rule violation).
      Inayos din: result card sumusunod sa tingin (36.5° → 8.7° mula sa gitna; Adobo rin), readable na ang
      "Bring the Onion" / "Kunin ang SANDOK" (`ReadableWorldText`). Sinigang + Adobo PlaythroughTest PASS. Commit b26eb0a.
      KULANG (QA review): (a) safety pop-up tumatakip sa hinihiwa habang may hawak na kutsilyo (shared sa Adobo →
      tanong kay Niel sa ibaba); (b) nakalapag na mangkok/plato nasa harap ng ibabang bahagi ng result card (low);
      (c) S5-polish na nakita ulit: kanang kamay halos wala sa frame habang hinihiwa ang labanos (05.png), laman ng
      kaldero mukhang itlog (17.png). Hindi pa naulit ang QA review pagkatapos ng fix.
      2026-11-19 (supervised, Niel): (a) SAGOT ni Niel = "ipakita bago close-up" → DONE commit 0bb185f: StirCameraLock
      hinihintay mawala ang safety pop-up bago mag-chop close-up; bawal din mag-chop habang naghihintay (ChopReady).
      Sinigang + Adobo PlaythroughTest PASS (100/3, 75/1). NATITIRA: (b), (c).
      DONE 2026-11-19 (commit bf11e25): (b) ang "mangkok sa harap ng result card" + nakatagilid na card = ang GRAB na
      naglapag ng mangkok ay kumukuha RIN ng kutsilyo → naka-chop POV ang camera. GrabSystem: ang pindot na tumapos sa hold
      ay hindi na nagga-grab. (c) laman ng kaldero: pork cubes + kamatis + labanos + kangkong (hindi na mukhang itlog);
      kanang kamay sa labanos: kita na (HandPose 14-15). UI parity 61/0/0 PASS.
- [x] S7. `SinigangPrepScene` (Level 1) tulad ng AdoboPrepScene + MainMenu Sinigang → Prep → SinigangScene.
      DONE: prep test (lahat ng 12 item sa mesa → GOOD JOB; distractor → MALI) PASS.
      2026-11-18 run13 (commit 032a36e, WIP): `BuildSinigangPrepScene.cs` + `PrepTest`/`PrepTestRunner` (TestReports/PrepTest),
      `PrepLevelManager.dishName`, MainMenu Sinigang → SinigangPrepScene. 1st PrepTest: FAIL 10/12 (Radish→Chili, Kangkong→Pot
      grab conflicts; distractors 3/3 MALI OK). Layout + test approach inayos sa code pero HINDI pa na-rebuild/na-verify.
      KULANG: rebuild + PrepTest PASS, checklist board siksik (13 linya, PrepTest/10-11.png), QA review, Adobo+Sinigang PlaythroughTest.
      DONE 2026-11-19 (supervised): rebuild → Sinigang PrepTest PASS 12/12 (3/3 distractor MALI, GOOD JOB, NEXT → SinigangScene),
      Adobo PrepTest PASS 9/9. Checklist board 2 column (`PrepLevelManager.checklistText2`, 1300 lapad, 42 bold, walang
      auto-shrink). Bug sa parehong prep: GOOD JOB panel lumulubog sa pader (text lang ang kita) → BG/button naka-UI_Overlay na
      (BuildAdoboPrepScene.BuildCompletePanel). Hindi pa: hiwalay na QA review.
- [x] S8. Final: Adobo + Sinigang tests PASS, CLAUDE.md na-update, buod para kay Niel.
      DONE 2026-11-19: Sinigang PlaythroughTest PASS (100/3/0, 75/1/3), Adobo PASS (100/3/0, 75/1/3), Sinigang PrepTest 12/12,
      Adobo PrepTest 9/9, UI Parity 61/0/0. CLAUDE.md: bagong section "Sinigang (Level 1 prep + Level 2 cooking)".
      Buod: `TestReports/Nightly/2026-11-19-SINIGANG-DONE.md`. SUSUNOD: desisyon ni Niel — i-merge ang nightly/sinigang sa main
      (hindi ginagawa ng loop), tapos Curry → Kaldereta.

## Mga tanong para kay Niel
(Isulat dito ang tanong + ituloy ang ibang milestone habang naghihintay.)
- [BAGO 2026-11-24 run18] (1) Ang `ProjectSettings/EditorBuildSettings.asset` ay may LUMANG guid para sa SinigangScene, CurryScene at KalderetaScene (tama ang path, pero iba ang guid sa .meta — ginagawa ng builder na bagong asset ang scene bawat rebuild). Bawal sa loop ang Project Settings: paki-buksan ang Build Settings sa Unity (aayusin nito ang guid) bago mag-build ng APK, o sabihin kung puwede kong galawin. (2) OK ba ang 13 required sa Kaldereta prep (kasama ang Water/pitsel), hindi 12? (3) Hindi pa naka-merge sa main ang Kaldereta (K1–K8) + StirCameraLock fix — ikaw ang magme-merge.
- [SINAGOT 2026-11-23 23:20 ni Niel — APRUBADO, simulan ang K1] **FINAL na Kaldereta recipe = 17 steps** (pinagsama ang proposal sa ibaba + sagot ni Niel): Cut Beef x6 / Garlic x6 / Onion x4 / Potato x4 / Carrot x4 → Add Garlic, Onion, Beef → Add TomatoSauce → Add Water (pitsel ng Sinigang) → Cook 12 s → Add Potato, Carrot, LiverSpread, BellPepper → Stir 3 s → Serve sa PLATO. Lutuan = KALDERO (gaya ng Sinigang). Q3 keso/gisantes = WALA (simple). Q4 Measure step = WALA. **GOAL ni Niel: tapos ang buong Kaldereta (K1–K8) bago matapos ang 2026-11-24.**
  Orihinal na proposal ng run17: **Kaldereta recipe proposal (Beef Kaldereta, Pinoy style).**
  Isulat lang ang "OK" o ang babaguhin mo sa ilalim nito. (Ang lumang `KalderetaSteps` ay 7 Add-step lang, walang hiwa/luto.)
  | # | Type | Ingredient | Dami/Oras |
  |---|------|-----------|-----------|
  | 1 | Cut | Beef (baka, `beef steak.glb`) | x6 (cubes) |
  | 2 | Cut | Garlic | x6 (mince gaya ng Adobo) |
  | 3 | Cut | Onion | x4 |
  | 4 | Cut | Potato | x4 |
  | 5 | Cut | Carrot | x4 |
  | 6 | Add | Garlic | (gisa) |
  | 7 | Add | Onion | |
  | 8 | Add | Beef | |
  | 9 | Add | TomatoSauce | |
  | 10 | Cook | — pakulo (palambutin ang baka) | 12 s (bantay sa kalan) |
  | 11 | Add | LiverSpread | |
  | 12 | Add | Potato | (diced) |
  | 13 | Add | Carrot | (diced) |
  | 14 | Add | BellPepper | |
  | 15 | Stir | — | 3 s |
  | 16 | Serve | kaldereta sa plato (serve-to-hand → ilapag) | |
  Safety: pareho (hugas −10, bantay sa kalan −5, patayin ang gas −10) → tests 100/3★/0 at 75/1★/3.
  Prep (Level 1), kailangan sa mesa (12): Beef, Garlic, Onion, Potato, Carrot, TomatoSauce, LiverSpread, BellPepper,
  Kaldero/Pan, Sandok, Plate, Knife. Distractors: SoySauce, Vinegar, BayLeaves, SinigangMix, Kangkong, Radish, Pork,
  Chicken, CurryPowder, CoconutMilk, Patis, Egg.
  Models: meron na — beef (`beef steak.glb`), garlic, onion/patatas/carrot/bell pepper (Curry), liver spread (lata),
  tomato sauce (prep). KULANG → placeholder: lutong kaldereta sa plato (pula-orange na sauce + beef cubes + gulay).
  Mga tanong:
  - Q1: 16 steps OK, o paikliin (hal. tanggalin ang Cut Garlic + Add Garlic → 14)?
  - Q2: Lutuan — KALDERO (gaya ng Sinigang, mas bagay sa nilaga/stew) o PAN (gaya ng Adobo/Curry)?
  - Q3: Isasama ba ang keso (cheese) o gisantes (green peas) sa dulo? (Wala pang model; placeholder kung oo.)
  - Q4: Seasoning — may Measure step ba (Patis o asin/paminta 1 tbsp), o wala?
  - Q5: Paghahatid — plato o mangkok?
  Iminumungkahing milestones pagka-apruba: K1 recipe → K2 props/placeholder → K3 BuildKalderetaScene → K4 serve+cook
  → K5 kamay/grips → K6 UI parity → K7 KalderetaPrepScene → K8 final.
- [SINAGOT 2026-11-23] Sabay na nag-fire 02:00: hindi duplicate — sarado ang app/PC noong 8 PM kaya tumakbo pagbukas, kasabay ng 1:30 AM task. Lock file ang solusyon (gagawin hiwalay).
- [SINAGOT 2026-11-23] Na-merge na ni Niel ang nightly/sinigang sa main (256b8b7). Susunod: Kaldereta recipe proposal (HUWAG i-build hangga't hindi inaaprubahan).
- [SINAGOT 2026-11-23] OK ang pagtago ng wall checklist habang bukas ang GOOD JOB panel — panatilihin.
- [SINAGOT 2026-11-23] Disk: may ~9 GB libre na. Bantayan pa rin (≥ 5 GB bago magsimula).
- [SINAGOT 2026-11-23, Niel: "ano yung mas maayos"] C6 QA: (1) minced garlic → gawing cream na may konting dilaw (hal. 0.93,0.86,0.62), hindi puting bubog — sa LAHAT ng scene na may garlic (shared sa Adobo → patakbuhin ang Adobo regression). (2) Result card → itaas nang kaunti (o itulak pataas/palayo) para kita pa rin ang inilapag na ulam sa ilalim; pareho sa lahat ng recipe. Pagkatapos: QA review ulit → [x] ang C6.
- [SINAGOT 2026-11-19 ni Niel — APRUBADO, simulan ang C1] Mga sagot: Q1 = 17 steps, KASAMA ang sibuyas (Cut + Add Onion); Q2 = HIHIWAIN ang bawang (Cut Garlic x6, mince gaya ng Adobo — idagdag bilang Cut step bago ang Cut Onion → 18 steps na); Q3 = PAN / kawali (gaya ng Adobo); Q4 = KASAMA ang BellPepper; Q5 = ihahain sa PLATO (gaya ng Adobo).
  Orihinal na proposal: **Curry recipe proposal (Chicken Curry, Pinoy style).** HINDI ito ibi-build hangga't
  hindi mo inaaprubahan (NIGHTLY_LOOP §4). Isulat lang ang "OK" o ang babaguhin mo sa ilalim nito.
  | # | Type | Ingredient | Dami/Oras |
  |---|------|-----------|-----------|
  | 1 | Cut | Chicken | x9 (parehong carve + lipad sa plato gaya ng Adobo) |
  | 2 | Cut | Potato (patatas) | x4 |
  | 3 | Cut | Carrot | x4 |
  | 4 | Cut | Onion (sibuyas) | x4 |
  | 5 | Add | Pan / Kaldero sa kalan | (gisa — gamitin ang Pan ng Adobo?) |
  | 6 | Add | Garlic | (minced, galing sa board — kasama ba sa Cut? tingnan Q2) |
  | 7 | Add | Onion | (diced) |
  | 8 | Add | Chicken | (diced) |
  | 9 | Measure | Patis | 1 tbsp |
  | 10 | Add | CurryPowder | |
  | 11 | Add | CoconutMilk (gata) | |
  | 12 | Add | Potato | (diced) |
  | 13 | Add | Carrot | (diced) |
  | 14 | Cook | — pakulo | 12 s (bantay sa kalan) |
  | 15 | Add | BellPepper | |
  | 16 | Stir | — | 3 s |
  | 17 | Serve | curry sa plato/mangkok (serve-to-hand → ilapag) | |
  Safety: pareho sa Adobo/Sinigang (hugas-kamay −10, huwag iwan ang kalan −5, patayin ang gas −10) → tests 100/3★/0 at 75/1★/3.
  Prep level (Level 1), kailangan sa mesa (12): Chicken, Garlic, Onion, Potato, Carrot, CurryPowder, CoconutMilk,
  BellPepper, Patis, Pan/Kaldero, Sandok, Knife (+ Plate). Distractors: SoySauce, Vinegar, BayLeaves, SinigangMix,
  Kangkong, Radish, Pork, Beef, TomatoSauce, LiverSpread, Egg.
  Models: meron na — chicken (AI parts + carve), garlic (mince), potato/carrot (primitive pa lang sa prep), bell pepper
  (Vegetable Pack), curry powder jar, gata (primitive), onion (Sinigang planar slices). KULANG → placeholder: lutong curry
  sa plato. Mga tanong:
  - Q1: 17 steps — masyadong mahaba ba para sa estudyante? Puwedeng tanggalin ang Cut Onion + Add Onion (→ 15).
  - Q2: Garlic — hihiwain din ba (Cut Garlic x6 gaya ng Adobo), o diretso na lang Add?
  - Q3: Lutuan — Pan (kawali, gaya ng Adobo) o Kaldero (gaya ng Sinigang)?
  - Q4: Bell pepper — isasama ba, o tanggalin (mas simple)?
  - Q5: Paghahatid — plato (gaya ng Adobo) o mangkok?
  Iminumungkahing milestones pagka-apruba: C1 recipe → C2 placeholders → C3 BuildCurryScene (kopya ng AdoboScene)
  → C4 serve + cook → C5 kamay/grips → C6 UI parity → C7 CurryPrepScene → C8 final.
- [SINAGOT 2026-11-19: "Ipakita bago close-up" → tapos, commit 0bb185f] 2026-11-17 (S6): Habang naghihiwa (hawak ang kutsilyo), tinatakpan ng safety pop-up ("INGAT SA KUTSILYO",
  "TAMA! MALINIS NA ANG KAMAY") ang pagkain sa board ng ~4 s — pareho sa Adobo. Alin ang gusto mo: (1) itaas/paliitin
  ang pop-up habang may hawak na tool, (2) ipakita ang pop-up BAGO pumasok sa chop close-up (hal. pagka-grab ng kutsilyo,
  hintayin munang mawala bago mag-close-up), o (3) iwan na lang (4 s lang naman)? Tingnan
  `TestReports/UIParity/sinigang_shots/01.png`.

## Curry milestones (aprubado 2026-11-19)
- [x] C1 recipe — `RecipeManager.CurrySteps` = 17 steps (commit sa ibaba): Cut Chicken x9 / Garlic x6 / Onion x4 / Potato x4 / Carrot x4 → Add Garlic, Onion, Chicken → Measure Patis 1 tbsp → Add CurryPowder, CoconutMilk, Potato, Carrot → Cook 12 s → Add BellPepper → Stir 3 s → Serve (plato). Ang "Add Pan" ng proposal ay HINDI step: gaya ng Adobo, nakapatong na ang kawali sa kalan (Q3 = Pan lang ang lutuan). HINDI pa na-compile/natest sa Unity (sarado ang Editor noong ginawa) — i-verify sa simula ng susunod na run. Ang lumang CurryScene ay hindi pa tugma (walang knife/board para sa Cut) hanggang C3.
- [x] C2 models — `Assets/Editor/CurryProps.cs`: reuse Vegetable Pack Potato/Carrot/Red Bell Pepper, Sinigang Onion + Patis, prep CurryPowder jar + Gata can; BAGO: `CurryPlate()` = lutong chicken curry sa puting plato na may asul na rim (lathe), dilaw-orange na sauce, totoong AI chicken parts (kinulayang luto), patatas/carrot cubes, bell pepper strips. Prefabs: `Assets/Models/Placeholders/Curry_*.prefab` (menu Tools → Monster Chef → Curry → Save Curry Placeholder Prefabs). Preview: `TestReports/Curry/C2_plate.png`, `C2_props.png`. Compiled OK sa Unity (C1 din). Ang planar slices ng Potato/Carrot (Cut) → gagawin sa C3 gaya ng Sinigang `AddPlanarSlices`.
- [x] C3 BuildCurryScene — `Assets/Editor/BuildCurryScene.cs` (menu Tools → Monster Chef → Curry → Build Curry Scene (C3)): kopya ng AdoboScene; tinanggal ang SoySauce/Vinegar/BayLeaves; Patis sa puwesto ng toyo, CurryPowder sa suka, Onion/Potato/Carrot/Gata/BellPepper sa isang hilera sa gilid ng east table (0.40 m pagitan — sa unang run, 14 cm lang ang carrot at bell pepper kaya maling item ang na-grab); planar slices sa Onion/Potato/Carrot; kahoy na board + maliit na CHOP label + stir label + small-chop tuning (kopya ng Sinigang); kulay-curry ang laman ng kawali (+patatas/carrot/pepper bits); serve = CurryProps.CurryPlate. PlaythroughTest Curry PASS 100/3★/0 at 75/1★/3; Adobo regression PASS. Mga shot: `TestReports/Curry/C3_playthrough/` (11 hiwa ng patatas, 14 carrot, 26 halo, 28 hawak ang curry, 31 result card).
- [x] C4 serve + cook — nagawa na sa C3: kusa ang Cook (12 s), kulay-curry ang laman ng kawali, curry plate sa kamay → ilapag → result card "CURRY COMPLETE!" (C3 shots 26, 28, 31).
- [x] C5 kamay/grips — Hand Pose Report (Curry) (`HandPoseReport.RunCurry`, menu Tools → Monster Chef → Hand Pose Report (Curry)): hawak ang bawat bagong item + hiwa ng 5 sangkap + halo + curry sa kamay. Isang mali: ang carrot ay nakapatong sa bukas na palad (Auto → Tray dahil pahilis ang mesh) → `handGrip = Wrap` sa builder. Curry PASS ulit 100/3★ + 75/1★. Shots: `TestReports/Curry/C5_handpose/` (04 carrot, 24 curry sa kamay). Pareho sa Sinigang: medyo nasa ilalim ng mga daliri ang bilog na items (hindi blocker).
- [x] C6 UI parity — DONE 2026-11-23 run17 (commits b392a03, 0b6e7aa), ayon sa sagot ni Niel: (a) minced garlic = matte cream
      (0.93,0.86,0.62) sa Adobo + Curry (`FixMincedGarlicColor.cs`, menu "Fix Minced Garlic Colour"; tinatawag din ng
      BuildSlicedIngredients); (b) result card 16° SA ITAAS ng tingin (`ScoreHUD.resultLiftDeg`) → kita ang inilapag na ulam;
      QA #1 nakitang tinatakpan pa rin ng huling gas pop-up ang ulam → `SafetyMonitor.completeLift` 0.20 m (itinataas ang
      pop-up kapag tapos na ang recipe) + itinatago ang SCORE pill pagka-complete (natatakpan nito ang title ng pop-up).
      Curry PASS 100/3★/0 + 75/1★/3, Adobo PASS 100/3★/0 + 75/1★/3. QA re-review: walang high/medium; goals 1-3 YES.
      Shots: `TestReports/Curry/C6c_curry/`, `TestReports/Curry/C6c_adobo/`. HINDI natapos: Sinigang PlaythroughTest
      (nawalan ng focus ang Unity, inabot ng 90 min) → patakbuhin sa simula ng susunod na run (shared SafetyMonitor/ScoreHUD).
      (luma) 2026-11-20 run15 (commit 99b8bb1): `UIParityCheck` Curry = PASS (61 props, 0 diff, 0 rule; menu Tools → Monster Chef → Curry → UI Parity Check). Curry PlaythroughTest PASS 100/3★/0 + 75/1★/3, Adobo PASS 100/3★/0 + 75/1★/3. QA fix: ang minced garlic ay nasa board habang hinihiwa ang onion/potato/carrot → nilipat sa counter sa pagitan ng board at chicken pile, mas siksik (`BuildCurryScene` 3b). Shots: `TestReports/Curry/C6_playthrough/` (11, 14 = malinis na board).
      KULANG (QA, shared sa Adobo — tanong kay Niel sa ibaba): (a) mukhang "bubog" ang minced garlic model (puting angular bits); (b) ang inilapag na ulam ay natatakpan ng "PINATAY ANG GAS" pop-up at ng result card (pareho sa Adobo 16/18.png); (c) maliit ang result card sa laptop mode (pareho sa Adobo; ayon sa CLAUDE.md, husgahan sa VR view).
- [x] C7 CurryPrepScene — 2026-11-20 run15 (commit 5857b4c, WIP): `Assets/Editor/BuildCurryPrepScene.cs` (menu Curry → Build Curry Prep Scene) — kopya ng AdoboPrepScene, +Patis sa shelf, 13 required, 2×7 slots, 2-column checklist; MainMenu Curry → CurryPrepScene → NEXT → CurryScene. `PrepTest.RunCurry()` PASS 13/13, 3/3 distractor MALI, GOOD JOB, NEXT → CurryScene. Shots: `TestReports/Curry/C7_prep/`.
      KULANG: (1) `PrepLevelManager` fix (itago ang HUD card kapag lumabas ang GOOD JOB panel — 3 panel nagpapatong sa 11–13.png) ay HINDI pa na-compile/natest (napuno ang C: drive); (2) i-run ulit: Curry + Adobo + Sinigang PrepTest; (3) ulitin ang QA review; (4) iba pang QA notes: Plate sa kamay malaki/baligtad (10.png), maliit na teksto sa GOOD JOB panel.
      DONE 2026-11-23 (loop, commit 11709af): na-compile + na-verify ang HUD-card fix; QA (Sonnet) #1 HIGH = GOOD JOB panel nakapatong sa checklist board (parehong istilo → hindi mabasa) → itinatago na ang board habang bukas ang panel; mas malaking mensahe (autosize 36–44, 3 linya), maikling "Level 1 [OK] >> Level 2" na linya, bagong shot "GOOD JOB panel (malapit, 1.5 m)". Rebuild Adobo → Sinigang → Curry prep. PrepTest Curry 13/13, Sinigang 12/12, Adobo 9/9 (3/3 MALI bawat isa). QA re-review: wala nang high; natitirang low = reticle-dot sa text (gaze reticle), mabilis na test kaya mukhang "stale" ang MALI card, hover label "Potato".
- [x] C8 final — DONE 2026-11-23: Curry PlaythroughTest PASS (100/3★/0, 75/1★/3), Sinigang PASS (100/3★/0, 75/1★/3), Adobo PASS (100/3★/0, 75/1★/3), 3 PrepTest PASS, CLAUDE.md bagong section "Curry (Level 1 prep + Level 2 cooking)". Shots: `TestReports/Curry/C8_playthrough/`. NOTE: C6 ay `[ ]` pa rin — naghihintay ng sagot ni Niel sa 2 QA tanong (garlic "bubog", result card sa harap ng ulam). SUSUNOD: desisyon ni Niel — i-merge ang nightly/sinigang sa main; tapos Kaldereta (recipe proposal muna).

## Kaldereta milestones (aprubado 2026-11-23) — DEADLINE: 2026-11-24 (Niel)
Kopyahin ang pattern ng Curry/Sinigang (BuildCurryScene, BuildSinigangScene kaldero, CurryProps). Bilisan: isang milestone = isang commit, tests ang hukom.
- [x] K1 recipe — `RecipeManager.KalderetaSteps` = 17 steps (2026-11-23, supervised). Hindi pa na-compile sa Unity — i-verify sa simula ng susunod na takbo (pareho ang syntax ng Curry). Ang lumang KalderetaScene ay hindi tugma hanggang K3.
- [x] K2 models — `KalderetaProps.cs` (3pm run) + 2026-11-24 run18: ang hiwa ng baka ay patag na slab na may marbled na texture ng steak (`BeefSlabs`, dati ay pulang "hotdog"). QA (Sonnet) 3 beses → OK na ang baka.
- [x] K3 BuildKalderetaScene — DONE 2026-11-24 run18 (commit ccb6340). Root cause ng correct-run FAIL: `StirCameraLock` hindi ibinabalik ang CameraRig pagbitaw ng sandok/kutsilyo → naiiwan ang ulo ~1 m palayo sa katawan sa 1.84 m (shared bug sa LAHAT ng recipe; naayos). Kaldereta PlaythroughTest PASS 100/3★/0 + 75/1★/3. Regression: Adobo, Sinigang, Curry PASS (100/3★/0, 75/1★/3). Shots: `TestReports/Kaldereta/K3_playthrough/`.
- [x] K4 serve + cook — kasama sa K3 (Cook 12 s sa gitna, kaldereta plate sa kamay → ilapag sa counter → "KALDERETA COMPLETE!").
- [x] K5 kamay/grips — `HandPoseReport.RunKaldereta()` (commit 342704b), 25 shots sa `TestReports/Kaldereta/K5_handpose/`. QA: walang high; medium = carrot/lata maliit sa daliri, pagkain natatakpan ng kaliwang kamay habang naghihiwa (pareho sa Curry, hindi blocker).
- [x] K6 UI parity + QA — `UIParityCheck` Kaldereta PASS (62 props, 0 diff; bagong menu Kaldereta → UI Parity Check). QA mediums na natitira ay shared sa Adobo/Sinigang/Curry (maliit na text ng result card sa laptop mode, gas pop-up sa harap ng kalan, cut-off na world labels sa laptop view).
- [x] K7 KalderetaPrepScene — DONE 2026-11-24 run18 (commit 6b525aa): Beef/Chili pinagpalit sa ref (GRAB sa Beef = Chili dati), MainMenu Kaldereta → KalderetaPrepScene. `PrepTest.RunKaldereta()` PASS 13/13, 3/3 MALI, GOOD JOB, NEXT → KalderetaScene. QA: mga "high" (reticle-dot sa GOOD JOB text, manok sa itaas ng ref) ay pareho sa Curry/Adobo prep (base layout) — hindi bago. Builder warning: Beef ↔ Carrot bahagyang nagdidikit sa ref (hindi nakita ng QA). 13 required (kasama Water) — tingnan tanong.
- [x] K8 final — 2026-11-24 run18: Playthrough Adobo/Sinigang/Curry/Kaldereta PASS; PrepTest Adobo 9/9, Sinigang 12/12, Curry 13/13, Kaldereta 13/13; CLAUDE.md bagong section "Kaldereta (Level 1 prep + Level 2 cooking)". TAPOS ANG LAHAT NG 4 RECIPE.

## Log (pinakabago sa itaas)
- 2026-11-24 21:02-21:45 (loop run18) — KALDERETA TAPOS (K2–K8). Commits ccb6340 (StirCameraLock rig restore + beef slabs), 6b525aa (K7 prep + MainMenu), 342704b (K5/K6 tools), + CLAUDE.md/progress. Lahat ng 4 Playthrough + 4 PrepTest PASS, UIParity Kaldereta PASS. QA (Sonnet) 5 review. Usage: weekly 44→49%, 5-hour 3→44%. Ulat: `TestReports/Nightly/2026-11-24.md`.
- 2026-11-24 15:20-16:45 (3 PM dagdag na takbo) — K2 + K3 code, K7 WIP. Kaldereta Playthrough: 75/1/3 PASS, tamang laro FAIL (plato lumapag sa labas ng pader). Gulo: sabay na 'madaling-araw' session nag-checkout ng main 15:21 → ~50 min sa maling branch; Unity hindi nagre-recompile ng nabagong .cs (rename ang solusyon). Usage: weekly 33→40%, 5-hour 6→58%. Ulat: `TestReports/Nightly/2026-11-24-3pm.md`.
- 2026-11-24 15:20 (loop madaling-araw, NA-DELAY: naka-schedule 01:30 pero 15:20 nag-fire) — HINDI nagsimula: lampas na sa 3:00 AM cutoff (bawal magsimula ng bagong milestone; baka gamit ni Niel ang PC ngayong araw). Sarado rin ang Unity at hindi ma-load ang unity-mcp tools. Walang ginalaw na code/scene. Disk 8.6 GB libre (OK). Usage: weekly 33%, 5-hour 6%. Susunod: K2 (Kaldereta props) — DEADLINE ni Niel ngayong 2026-11-24, kaya mas mainam na supervised session o ang 8 PM run. Ulat: `TestReports/Nightly/2026-11-24-madaling-araw.md`.
- 2026-11-23 20:08-21:40 (loop run17) — C6 TAPOS (b392a03, 0b6e7aa): cream garlic, result card + huling pop-up sa itaas ng ulam, SCORE pill nakatago pagka-complete. Curry + Adobo PlaythroughTest PASS (2× bawat isa). QA (Sonnet) 2 beses → walang high/medium. Kaldereta recipe proposal → "Mga tanong para kay Niel" (walang build). Sinigang regression HINDI natapos (Unity nawawalan ng focus → hindi tumatakbo ang delayCall/Play; inabot ng 90 min, pinahinto ko ang Play bago mag-checkout main). Usage: weekly 23→28%, 5-hour 3→43%. Ulat: `TestReports/Nightly/2026-11-23-run17.md`.
- 2026-11-23 02:00-03:05 (loop run16) — C7 + C8 TAPOS (commit 11709af + CLAUDE.md/progress commit). Lahat ng test PASS (Curry/Sinigang/Adobo Playthrough + 3 PrepTest). PANGANIB: dalawang loop session ang sabay na tumakbo — ang isa (02:04) ay nakakita ng isPlaying=true (ang test ko) at nag-checkout ng main habang bukas ang Editor → nawala ang CurryPrepScene sa disk; ibinalik ko sa nightly/sinigang at nag-Refresh, walang nasira. Usage: weekly 8→12%, 5-hour 3→37%. Ulat: `TestReports/Nightly/2026-11-23.md`.
- 2026-11-23 02:00 (loop madaling-araw) — HINDI nagsimula: Unity (binuksan ko 1x, wala pang bukas) ay isPlaying=true. Walang ginalaw. Usage: weekly 8%, 5-hour 3%. Ulat: `TestReports/Nightly/2026-11-23-madaling-araw.md`.
- 2026-11-20 20:00-21:05 (loop run15) — C6 code + C7 WIP. Commits 99b8bb1, 5857b4c. UI parity Curry PASS; Curry + Adobo PlaythroughTest PASS; Curry PrepTest PASS 13/13; Sinigang PrepTest PASS (12/12). HUMINTO: puno ang C: drive (0 MB libre, 238 GB) — hindi na makapag-compile/test ang Unity nang ligtas. Binura ko lang ang mga PNG sa `TestReports/PlaythroughTest/` na eksaktong kopya ng `TestReports/Curry/C6_playthrough/` (36 MB) para makapag-commit. Usage: weekly 45→47%, 5-hour 30→47%. Ulat: `TestReports/Nightly/2026-11-20.md`.
- 2026-11-20 (supervised) — C3 BuildCurryScene, Curry + Adobo tests PASS. Paalala: kapag walang focus ang Unity window, hindi tumatakbo ang `delayCall` (test/refresh) — ipa-focus muna (Alt + SetForegroundWindow).
- 2026-11-20 (supervised, Niel: "Simulan mo na ngayon ang C1") — C1: bagong 17-step CurrySteps sa RecipeManager. C2: CurryProps + lutong curry sa plato (3 bersyon: itlog → hotdog → totoong AI chicken parts). Binuksan ulit ang Unity; walang compile error.
- 2026-11-19 21:02-21:10 (loop run14) — Lahat ng Sinigang milestones [x] na; ayon sa §4, Curry recipe proposal lang ang ginawa (nasa "Mga tanong para kay Niel"), walang build. Hindi binuksan ang Unity (walang code change → walang regression na susuriin; huling Adobo PASS = 0a441b6, pareho ang code). Usage: weekly 12→12%, 5-hour 2→~3%. Ulat: `TestReports/Nightly/2026-11-19.md`.
- 2026-11-19 09:15-12:10 (supervised, Niel umalis ng 4 oras: "tuloy-tuloy hanggang S8") — S6, S7, S8 TAPOS. Commits 0bb185f (pop-up bago close-up), 9c20c1a (S7 prep + 2-column checklist + GOOD JOB panel), bf11e25 (knife-after-serve + laman ng kaldero), + ito (CLAUDE.md + progress). Lahat ng test PASS. Paalala: kapag naka-lock ang screen, humihinto ang Unity (dito huminto ang test ng ~40 min).
- 2026-11-18 20:00-21:15 (loop run13) — S7 WIP, commit 032a36e: SinigangPrepScene builder + bagong PrepTest. PrepTest FAIL 10/12 (2 grab-conflict bug, inayos sa code, hindi pa na-verify). Huminto: nag-hang ang Unity MCP (2× 30-min timeout pagkatapos ng `AssetDatabase.Refresh()` sa RunCommand; huminto ang Editor.log sa script import). Hindi ko kinill si Unity. Adobo test HINDI napatakbo. Usage: weekly 2→3%, 5-hour 2→11%. Ulat: `TestReports/Nightly/2026-11-18.md`.
- 2026-11-17 20:00-20:55 (loop run12) — S6: UIParityCheck PASS + result card fix + readable hints, commit b26eb0a. Sinigang PASS + Adobo PASS (3 Sinigang runs, 2 Adobo). QA (Sonnet) 17 findings → 3 inayos, ilan hindi kumpirmado, natitira = KULANG (S6 `[ ]`). Huminto: weekly usage 83% (malapit sa 85% "huwag magsimula" threshold — desisyon ko para hindi maubos ang weekly ni Niel). Usage: weekly 82→83%, 5-hour 46→54%. Ulat: `TestReports/Nightly/2026-11-17.md`.
- 2026-11-16 21:29-22:15 (loop run11) — S5: 4 fix (hover label, sleeve shards, mangkok, reticle), commit 7615e1a. Sinigang PASS + Adobo PASS (via Editor/MCP pagkatapos ng bagong §2 rule; unang bahagi ay CLI pa). QA (Sonnet) nakahanap ng natitirang isyu → S5 KULANG (d,f,g,h). Huminto: malapit sa 90 min. Usage: weekly 52→56%, 5-hour 2→27%. Ulat: `TestReports/Nightly/2026-11-16-run11.md`.
- 2026-11-16 02:23 (loop run10) — 90 min. S5 Hand Pose Report sa SinigangScene TUMAKBO (19 shots), 5 isyu nakalista (S5 KULANG). Root cause ng natitigil na Play: naka-minimize ang Unity window. MCP nag-hang sa dulo (baka naka-Play pa ang Unity). Usage: weekly 33→39%, 5-hour 75→36% (reset). Ulat: `TestReports/Nightly/2026-11-16-run10.md`.
- 2026-11-16 00:46 (loop run9) — Na-merge ang main (db06115). Huminto: MCP revoked sa 2nd call (Refresh), 2 retry pumalya. Walang milestone. Tingnan `TestReports/Nightly/2026-11-16-run9.md`. Usage: weekly 31→32%, 5-hour 66→69%.
- 2026-11-16 00:37 (loop run8) — S0 minarkahang [x] (ayon sa NIGHTLY_LOOP §7). S5: HandPoseReportRunner Sinigang-aware (compile OK). Huminto: MCP "Connection revoked" pagkatapos ng recompile, 2 retry pumalya. Tingnan `TestReports/Nightly/2026-11-16.md`. Usage: weekly 30→31%, 5-hour 58→60%.
- 2026-11-15 21:54 (loop, run 7) — HINDI nagsimula: Unity MCP "Connection revoked" kahit 2 retry na may ~45s pagitan (ayon sa bagong retry rule). Walang ginalaw na milestone. Tingnan `TestReports/Nightly/2026-11-15-run7.md`. Usage: weekly 26%, 5-hour 32%.
- 2026-11-15 21:43 (loop, run 5) — HINDI nagsimula: Unity MCP "Connection revoked" ulit (RunCommand + GetConsoleLogs). Walang ginalaw na milestone. Tingnan `TestReports/Nightly/2026-11-15-run5.md`. Usage: weekly 26%, 5-hour 25%.
- 2026-11-15 21:38 — HINDI nagsimula (run 4): Unity MCP "Connection revoked" ulit + merge conflict ng main sa NIGHTLY_PROGRESS.md (in-abort). Tingnan TestReports/Nightly/2026-11-15-run4.md. Usage: weekly 24%, 5-hour 15%.
- 2026-11-15 21:12 — HINDI nagsimula (run 3): Unity MCP "Connection revoked" ulit sa RunCommand. Walang nagawa. Tingnan TestReports/Nightly/2026-11-15-run3.md. Usage: weekly 24%, 5-hour 12%.
- 2026-11-15 20:30 — HINDI nagsimula: Unity MCP "Connection revoked" pagkatapos ng unang tawag (Unity bukas). Walang nagawa. Tingnan TestReports/Nightly/2026-11-15.md. Usage simula: weekly 23%, 5-hour 8%.
- 2026-11-15 21:51 (loop run6) — HINDI nagsimula: Unity MCP "Connection revoked" ulit. Walang ginalaw. Tingnan `TestReports/Nightly/2026-11-15-run6.md`. Usage: weekly 26%, 5-hour 29%.
- 2026-11-15 21:11 (loop) — HINDI nagsimula: Unity MCP "Connection revoked" (2nd call onward). Walang ginalaw na milestone. Tingnan `TestReports/Nightly/2026-11-15b.md`. Usage: weekly 24%, 5-hour 12%.
- 2026-11-15 (araw, Niel mismo ang nag-drive) — S1-S4 tapos. Commit `8b3dbf3` sa `main` (direkta, hindi sa
  nightly/sinigang — supervised session ito, hindi ang unattended loop). SinigangScene PASS, Adobo PASS.
  Susunod: S5 (hand poses) → S6 (readability) → S7 (prep scene) → S8 (final).
- 2026-11-15 gabi — S0 tapos (DONE check): Hand Pose Report CLI (`HandPoseReport.RunFromCommandLine`, exit 0, 17 screenshots sa TestReports/HandPose) + Adobo PlaythroughTest PASS (exit 0). HINDI pa nagagawa: ayusin ang screenshot framing ng PlaythroughTest (hindi pa na-diagnose). Usage sa simula: weekly 11%, 5-hour 35%.
- 2026-11-15 — Na-set up ang loop. Baseline: Adobo PlaythroughTest PASS (commit b8d7f61).

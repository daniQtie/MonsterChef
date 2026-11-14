# Nightly Dev Loop — Patakaran (huwag baguhin ng loop mismo)

Ito ang sinusunod ng 8 PM scheduled task. Si Niel lang ang puwedeng magbago ng file na ito.
State/memory: `NIGHTLY_PROGRESS.md`. Project rules: `CLAUDE.md`.

## 1. Bago magsimula (kapag may pumalya → huminto, isulat sa Log ng NIGHTLY_PROGRESS.md kung bakit)
1. Tandaan ang oras ng simula. Kunin ang usage (`get_usage`): itala ang weekly % at 5-hour %.
   - Kapag weekly ≥ 85% o 5-hour ≥ 80% → huwag magsimula.
2. Kapag bukas ang Unity (`tasklist` may `Unity.exe`) → ginagamit ni Niel → huwag magsimula.
3. `git status` sa `main`: kapag may hindi naka-commit na pagbabago → kay Niel iyon → huwag galawin, huwag magsimula.
4. Branch: kung wala pa ang `nightly/sinigang`, gawin mula sa `main`. Kung meron, `git checkout nightly/sinigang`
   at `git merge main` (para makuha ang bagong gawa ni Niel). May conflict → `git merge --abort`, bumalik sa main, huminto.

## 2. Trabaho
- Basahin ang `NIGHTLY_PROGRESS.md`; gawin ang SUSUNOD na hindi pa tapos na milestone (isa-isa, sa pagkakasunod).
- Lahat ng scene change ay sa editor script (`Assets/Editor/*.cs`, idempotent) — tingnan ang CLAUDE.md.
- Patakbuhin ang Unity sa command line (BACKGROUND, timeout 900 s; ~4 min bawat takbo):
  ```
  "/c/Program Files/Unity/Hub/Editor/6000.3.14f1/Editor/Unity.exe" -projectPath "C:/Users/umipi/MonsterChef" -executeMethod <Class.Method> [-testScene Assets/Scenes/X.unity] -logFile <scratchpad>/unity.log
  ```
  - Test: `PlaythroughTest.RunFromCommandLine` → exit 0 PASS, 2 FAIL, 3 hindi nakapagsimula, 4 watchdog.
  - Pag-compile lang / editor builder: gumawa ng sariling `RunFromCommandLine`-style static method na nag-`EditorApplication.Exit`.
  - Huwag `cd` sa loob ng `TestReports/` (nila-lock ng Windows ang folder).
- Pagkatapos ng bawat milestone: commit sa `nightly/sinigang` (malinaw na message + `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`),
  lagyan ng [x] ang milestone, isulat sa Log.

## 3. Ang HUKOM ay ang test, hindi ang sarili mong sabi
- Tapos lang ang milestone kapag pumasa ang "DONE" check nito (exit code / report), hindi dahil "mukhang ok".
- Gabi-gabi: **Adobo PlaythroughTest dapat PASS pa rin** (regression). Kapag nasira mo ito → ayusin bago tumuloy.
- BAWAL bawasan o luwagan ang mga check: huwag tanggalin/i-skip ang check, huwag baguhin ang expected na score/stars/errors,
  huwag i-catch ang failure para pumasa. Puwede lang MAGDAGDAG ng check.
- Visual: tingnan ang screenshots (Read ang .png). Bawat bug na makita → screenshot link + kung saan titingin.

## 4. Kailan titigil (alinman ang mauna)
- 90 minuto mula simula; o weekly usage +12 points mula simula; o 5-hour ≥ 80% (i-check ang usage pagkatapos ng bawat milestone).
- Parehong error 3 beses sunod-sunod (walang progreso) → isulat `BLOCKED:` + detalye sa Log at sa "Mga tanong para kay Niel", huminto.
- Tapos na lahat ng milestone ng dish → isulat ang buod, lumipat sa susunod na dish SA SUSUNOD NA GABI (Curry, tapos Kaldereta;
  gawan muna ng recipe proposal sa "Mga tanong para kay Niel" at HUWAG i-build hangga't hindi inaaprubahan ni Niel).

## 5. Bawal (kailangan ng pahintulot ni Niel)
- Mag-push, mag-merge sa `main`, mag-build/mag-install ng APK, gumalaw ng Firebase/admin web (`monsterchef-admin`),
  magbura ng asset na hindi gawa ng loop, mag-download ng kahit ano, magbago ng `NIGHTLY_LOOP.md`, Project Settings
  (graphics API, physics backend, input), o `Assets/Plugins/Android/AndroidManifest.xml`.
- Gumamit ng `yandere_simulator_cooking_club_props.glb`.

## 6. Pagtatapos (LAGI, kahit huminto nang maaga)
1. Commit ang natapos; `git checkout main` para bumalik si Niel sa main.
2. Isulat ang ulat sa `TestReports/Nightly/<YYYY-MM-DD>.md` (Taglish, tawagin si Niel sa pangalan):
   ano ang natapos (commit hashes), test results, bawat bug na may screenshot link (relative path) + kung saan titingin,
   mga tanong, gaano karaming usage ang nagamit, ano ang susunod bukas.
3. Idagdag sa Log ng `NIGHTLY_PROGRESS.md` (sa `nightly/sinigang` branch, i-commit bago mag-checkout main).
4. Huling mensahe ng session: maikling buod + link sa ulat.

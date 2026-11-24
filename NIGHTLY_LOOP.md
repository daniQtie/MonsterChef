# Nightly Dev Loop — Patakaran (huwag baguhin ng loop mismo)

Ito ang sinusunod ng 8 PM scheduled task. Si Niel lang ang puwedeng magbago ng file na ito.
State/memory: `NIGHTLY_PROGRESS.md`. Project rules: `CLAUDE.md`.

## 1. Bago magsimula (kapag may pumalya → huminto, isulat sa Log ng NIGHTLY_PROGRESS.md kung bakit)
0. **LOCK FILE (UNANG-UNA, bago ang lahat ng iba; Niel 2026-11-25).** Isang loop lang ang puwedeng humawak sa repo + Unity.
   - Tingnan ang `TestReports/Nightly/.loop.lock` (gitignored ang TestReports).
   - Kapag MERON at ang `started` sa loob ay mas bata sa **2 oras** → may ibang loop na tumatakbo → HUWAG magsimula,
     huwag galawin ang repo/Unity/branch (huwag ring mag-`git checkout`), isulat ang dahilan sa ulat, tapusin ang session.
   - Kapag WALA, o mas matanda sa 2 oras (patay/crashed na loop) → isulat/palitan ito: isang linya
     `started=<ISO oras> task=<pangalan ng scheduled task>`, tapos ituloy ang ibang checks.
   - Kapag huminto ka dahil sa ibang check sa ibaba → burahin ang lock na IKAW ang gumawa bago tapusin.
1. Tandaan ang oras ng simula. Kunin ang usage (`get_usage`): itala ang weekly % at 5-hour %.
   - Kapag weekly ≥ 85% o 5-hour ≥ 80% → huwag magsimula.
2. Kapag bukas ang Unity (`tasklist` may `Unity.exe`): iwanan nakabukas, GAMITIN ito via Unity MCP
   (`Unity_RunCommand`) sa trabaho ng section 2 — HUWAG ulit buksan/i-relaunch ng CLI. Tingnan muna kung
   tumutugon ang MCP (hal. simpleng `Unity_GetConsoleLogs` o query ng `EditorApplication.isPlaying`):
   - Tumutugon AT `isPlaying == false` → ituloy, gamitin ang editor via MCP.
   - `isPlaying == true` (posibleng aktibong Play session ni Niel) → huwag galawin, huwag magsimula.
   - "Connection revoked" ang sagot → ROOT CAUSE (kumpirmado sa console): pagkatapos ng recompile/domain-reload,
     30 segundo ang itinatakdang Unity sa pag-verify ng cloud account bago tumanggap ng bagong MCP client; kapag
     naunahan ng tawag ang 30s na window, revoked. HINDI ito permanenteng hang — SUBUKAN ULIT: hintayin ~45s
     (`sleep 45` sa shell, HINDI dapat i-poll nang mabilis-bilis), tapos tawagan ulit ang MCP (1 beses pang retry
     kung kinakailangan, max 2 retry). Kapag pumasa sa retry → ituloy normal. Kapag revoked pa rin pagkatapos ng
     2 retry → isulat sa Log, huwag galawin si Unity, huminto.
   - Hindi tumutugon ang MCP sa ibang paraan (naka-lock/hang, walang error, walang response) → huwag i-kill,
     huwag magsimula; isulat sa Log, subukan sa susunod na takbo.
3. `git status` sa `main`: kapag may hindi naka-commit na pagbabago → kay Niel iyon → huwag galawin, huwag magsimula.
4. Branch: kung wala pa ang `nightly/sinigang`, gawin mula sa `main`. Kung meron, `git checkout nightly/sinigang`
   at `git merge main` (para makuha ang bagong gawa ni Niel). May conflict → `git merge --abort`, bumalik sa main, huminto.

## 2. Trabaho
- Basahin ang `NIGHTLY_PROGRESS.md`; gawin ang SUSUNOD na hindi pa tapos na milestone (isa-isa, sa pagkakasunod).
- Lahat ng scene change ay sa editor script (`Assets/Editor/*.cs`, idempotent) — tingnan ang CLAUDE.md.
- **ISANG Unity Editor lang, LAGING BUKAS (Niel, 2026-11-16).** HUWAG patakbuhin ang Unity sa command line
  (`Unity.exe -executeMethod ...` ay nagbubukas ng bagong Unity at nagsasara pagkatapos — paulit-ulit na bukas/sara,
  at hindi rin ito puwede habang bukas ang Editor). Gamitin ang NAKABUKAS na Editor via Unity MCP (`Unity_RunCommand`):
  - Kung walang `Unity.exe` (Editor) na tumatakbo: buksan ito ISANG BESES sa simula
    (`Start-Process "C:\Program Files\Unity\Hub\Editor\6000.3.14f1\Editor\Unity.exe" -ArgumentList '-projectPath','"C:\Users\umipi\MonsterChef"'`),
    hintayin sa `%LOCALAPPDATA%\Unity\Editor\Editor.log` ang `[MCP Fix] MaxDirect override applied`. Iwanang bukas
    hanggang sa dulo ng takbo at PAGKATAPOS din (huwag isara sa §6).
  - Pagkatapos mag-edit ng .cs: `Unity_RunCommand` → `AssetDatabase.Refresh()`, tapos i-FOCUS ang Unity window
    (PowerShell: `ShowWindow(h, 9)` + `SetForegroundWindow(h)` sa `MainWindowHandle` ng Unity) — hindi nagre-recompile
    ang naka-background/minimized na Editor. Hintayin sa Editor.log na dumami ang `MaxDirect override applied` (= tapos
    ang domain reload) at walang `error CS`.
  - Builder: `Unity_RunCommand` na tumatawag ng static method (hal. `BuildSinigangScene.Build()`).
  - Test: `PlaythroughTest.Run("Assets/Scenes/X.unity", true)` → hintayin na ma-update ang
    `TestReports/PlaythroughTest/result.json` (`pass`, score/stars/errors bawat scenario).
  - Hand Pose Report: `HandPoseReport.RunSinigang()` (o `HandPoseReport.Run()` para sa Adobo) → hintayin ang
    `TestReports/HandPose/labels.txt` + lahat ng .png.
  - Ang "UNEXPECTED_ERROR ... SendMessage cannot be called during Awake" na sagot ng MCP ay WARNING lang — tumakbo pa rin
    ang command (tingnan ang `[Log]` lines).
  - **I-restart lang ang Unity kapag TALAGANG kailangan:** hindi na tumutugon ang MCP pagkatapos ng 2 retry na may ~45 s
    pagitan, naka-crash/hang ang Editor, o binago ang Project Settings/package na kailangan ng restart. Isang beses lang,
    isulat sa Log kung bakit. Bawal ang restart para lang "mag-refresh" o bawat test.
  - Ang mga `RunFromCommandLine` method ay para LANG kapag walang Editor at hindi ito mabuksan — hindi default.
  - Huwag `cd` sa loob ng `TestReports/` (nila-lock ng Windows ang folder).
- Pagkatapos ng bawat milestone: commit sa `nightly/sinigang` (malinaw na message + `Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>`),
  lagyan ng [x] ang milestone, isulat sa Log.
- **HUWAG TUMIGIL NANG MAAGA.** Pagkatapos ng isang milestone, tumuloy AGAD sa susunod. Bawal tapusin ang session
  (bawal ang huling mensahe/buod) hangga't walang tumatamang stop condition sa section 4. "Tapos na ang isang milestone"
  ay HINDI stop condition.

## 2b. Model (Niel, 2026-11-16) — tipid sa usage
- **Sonnet** ang default para sa magaan / paulit-ulit na trabaho: pagpapatakbo ng tests at Hand Pose Report, pagbasa ng
  screenshots, QA review, pag-port ng parehong pattern sa ibang item/scene, simpleng pag-tweak ng value. Gawin ito via
  **Agent tool na may `model: "sonnet"`** (bigyan ng maikli at kumpletong brief: files, ano ang gagawin, paano malalaman
  na tapos).
- **Opus 5.5** (ang session mismo, o Agent na `model: "opus"`) LANG kapag hindi na kaya ng Sonnet: bug na hindi naayos
  pagkatapos ng 2 subok ng Sonnet, bagong disenyo/arkitektura, mahirap na IK/kamay/physics na problema.
- Pagkatapos ma-solve ng Opus ang mahirap na bahagi → **balik sa Sonnet** para sa natitirang routine na trabaho.
- Isulat sa ulat (§6) kung aling bahagi ang ginawa ng Sonnet at alin ang kinailangan ng Opus.

## 3. Ang HUKOM ay ang test, hindi ang sarili mong sabi
- Tapos lang ang milestone kapag pumasa ang "DONE" check nito (exit code / report), hindi dahil "mukhang ok".
- **Adobo PlaythroughTest dapat PASS pa rin** (regression) — patakbuhin LANG kapag may nabago sa SHARED code sa takbong ito: anumang `Assets/scripts/*.cs` (GrabSystem, FirstPersonArms, StirCameraLock, SafetyMonitor, SlicedIngredient, atbp.), `Assets/Shaders/`, o ang builder ng Adobo / ng kitchen (`BuildAdoboPrepScene`, `ApplyKitchenTheme`, `CompactAdoboKitchen`, `AddSafetySystem`). Kapag ang nabago ay Curry/Sinigang/Kaldereta-only (kanilang builder, props, o test-runner) → LAKTAWAN ang Adobo test at isulat sa ulat "Adobo regression: nilaktawan (walang shared code na nabago)". Kapag hindi sigurado → patakbuhin. Kapag nasira mo ito → ayusin bago tumuloy. (Niel, 2026-11-23: para makatipid sa usage/oras ng Unity.)
- BAWAL bawasan o luwagan ang mga check: huwag tanggalin/i-skip ang check, huwag baguhin ang expected na score/stars/errors,
  huwag i-catch ang failure para pumasa. Puwede lang MAGDAGDAG ng check.
- **[x] lang kapag LAHAT ng bahagi ng DONE check ay pumasa, KASAMA ang QA review sa ibaba.** May kulang kahit isa →
  iwang `[ ]`, at isulat sa ilalim ng milestone kung ano pa ang kulang (`KULANG: ...`).

### 3b. Independent QA review (bagong hakbang — hindi ikaw mismo ang humuhusga sa itsura)
Pumasa man ang test (score/stars/exit code), hindi pa rin dapat ikaw (yung sumulat ng code) ang magsabing "maganda
na ang itsura" — baka bias ka sa sarili mong ginawa. Kaya PAGKATAPOS pumasa ang automated test ng isang milestone,
bago lagyan ng `[x]`:
1. Gamitin ang **Agent tool, subagent_type "general-purpose", model "sonnet"**, bagong context (walang alam sa code
   o disenyo na ginawa mo).
2. Prompt ng subagent: **ibigay LANG** (a) ang listahan ng bagong screenshot (`TestReports/PlaythroughTest/*.png`
   + labels.txt), (b) isang pangungusap kung ano ang dapat nangyayari sa milestone na ito (hal. "dapat makita at
   readable ang resulta card, maayos ang galaw ng kamay, walang nakikitang glitch"). HUWAG ibigay ang code o kung
   paano ito ginawa — titingnan lang niya ang resulta, parang bagong estudyanteng naglalaro.
3. Sabihin sa subagent: maghanap ng kahit anong hindi maganda — hindi readable na text, kakaibang galaw ng kamay,
   bagay na lumulutang/tumatagos/nawawala, mali ang kulay/laki, putol na UI, atbp. Isulat lahat, kahit maliit.
4. Kung may nahanap ang QA subagent na HINDI covered ng automated test: ituring itong bug — ayusin, patakbuhin ulit
   ang test, patakbuhin ulit ang QA review, bago lagyan ng `[x]`.
5. Isulat sa ulat: "QA review: [ok / X issue(s) found + paano inayos]".
- Visual (regular, hindi lang QA subagent): TINGNAN ang screenshots bawat takbo (Read ang .png) — lahat ng bagong
  shots ng binagong scene + ang Result/Inilapag/Naghahalo shots ng regression. Isulat sa ulat kung ILAN ang tiningnan.
  BAWAL isulat na "walang bug" kung hindi tiningnan. Bawat bug na makita → screenshot link + kung saan titingin.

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
1. Commit ang natapos; `git checkout main` para bumalik si Niel sa main. **Iwanang BUKAS ang Unity** (huwag isara).
   **HULING hakbang ng takbo (pagkatapos ng ulat at Log commit sa ibaba):** burahin ang `TestReports/Nightly/.loop.lock`
   KUNG ikaw ang gumawa nito (pareho ang `task=`). Huwag burahin ang lock ng ibang loop.
2. Isulat ang ulat sa `TestReports/Nightly/<YYYY-MM-DD>.md` (Taglish, tawagin si Niel sa pangalan):
   - **Bakit huminto:** aling stop condition sa section 4 ang tumama (o aling "Bago magsimula" check ang pumalya).
   - Ano ang natapos (commit hashes) at ano ang `KULANG` pa; test results (exit codes).
   - Bawat bug na may screenshot link + kung saan titingin. Ang link ay RELATIVE SA ULAT: mula `TestReports/Nightly/`
     → `../PlaythroughTest/10.png`, `../HandPose/HandPoseReport.png` (HINDI `HandPose/...`).
   - Ilang screenshot ang tiningnan.
   - Usage: weekly % at 5-hour % sa SIMULA at sa DULO, at oras ng simula/dulo.
   - Mga tanong, at ano ang susunod bukas.
3. Idagdag sa Log ng `NIGHTLY_PROGRESS.md` (sa `nightly/sinigang` branch, i-commit bago mag-checkout main).
4. Huling mensahe ng session: maikling buod + link sa ulat.

## 7. Mga paalala mula kay Niel (basahin bawat takbo; mas mataas kaysa NIGHTLY_PROGRESS.md)
- 2026-11-15: S0 (screenshot framing) + S1–S4 (Sinigang recipe/props/scene) tapos na, commit `8b3dbf3` sa `main`.
  Naayos din: ilang .fbx may baked Blender camera/light (`FixModelImportCameras.cs`) — patakbuhin ito bawat
  bagong model. Susunod: S5 (hand poses) → S6 (readability) → S7 (prep scene) → S8 (final).
- 2026-11-15 gabi: root cause ng paulit-ulit na "Connection revoked" sa Unity MCP — nasa console: "Account API
  did not become accessible within 30 seconds... due to network issues or editor focus." Hindi ito code bug;
  nangyayari pag UNFOCUSED/background ang Unity Editor window nang matagal (ang cloud account/entitlement check
  ni Unity.AI.Toolkit ay nag-timeout). Kapag nangyari ito: huwag i-kill/i-relaunch ang Unity, isulat sa Log,
  huminto. Hindi ito maaayos ng loop mismo — kailangan ni Niel na panatilihing may focus/visible ang Unity window
  paminsan-minsan (hindi kailangang active-click, basta hindi matagal na-minimize/covered).
- 2026-11-15: Idinagdag ang QA subagent review (section 3b) — gamitin ito bawat milestone bago lagyan ng `[x]`.

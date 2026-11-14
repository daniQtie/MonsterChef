# Monster Chef — Project Overview

> VR cooking simulation para sa Grade 11–12 Cookery students ng **Manaoag National High School**.
> Capstone project para sa **UEP**. Huling update: **2026-11-07**.

---

## 1. Ano ang game

Ang **Monster Chef** ay isang **VR cooking game** kung saan natututo ang estudyante na magluto ng mga lutong Pinoy step by step, gamit ang phone na nakalagay sa VR box at isang Bluetooth gamepad.

### Mga recipe
| Recipe | Mga hakbang (buod) |
|---|---|
| **Adobo** | Hiwain ang manok (9 chop) at bawang (6 chop) → ilagay ang manok → buhusan ng toyo (2 tbsp) at suka (1 tbsp) → bawang → dahon ng laurel → haluin → pakuluan → **i-serve** (hawak ang plato, ilapag sa mesa) |
| **Sinigang** | Baboy → kamatis → sibuyas → sinigang mix → labanos → kangkong → serve |
| **Kaldereta** | Baka → tomato sauce → patatas → carrot → liver spread → bell pepper → serve |
| **Curry** | Manok → bawang → curry powder → gata → patatas → carrot → serve |

> Ang Adobo ang pinaka-kumpleto (may hiwa, sukat, halo, luto at serve). Ang tatlong iba ay "ilagay ang sangkap" pa lang ang mekaniko.

### Paano maglaro
- **Tingin (gaze):** ang tinitingnan mo ang napipili; may lumalabas na pangalan sa ibabaw ng sangkap.
- **B button – Grab/Release:** kunin o bitawan ang sangkap/kutsilyo/sandok.
- **C button – Chop/Pour/Stir:** humiwa, magbuhos, o mag-click para magsimula/huminto sa paghalo.
- **A button – Walk:** pindot para maglakad, pindot ulit para huminto.

### Scoring
- Nagsisimula sa **100**; **−10** sa bawat maling sangkap na inilagay o ibinuhos.
- **Stars:** 3 kung walang mali, 2 kung 1–2 mali, 1 kung higit pa.
- Naka-save ang score sa **Firestore** (online) at sa **CSV** sa phone (backup).

---

## 2. Teknolohiya

| Bahagi | Gamit |
|---|---|
| Game engine | **Unity 6** (`6000.3.14f1`), Built-in Render Pipeline |
| Platform | **Android** (ARM64), **OpenGL ES 3** (naka-disable ang Vulkan — nagka-crash sa Mali/Huawei) |
| VR | **Custom stereo rig** (dalawang camera) + **Cardboard lens effect** — *hindi* gumagamit ng Unity XR / Oculus |
| Hardware | Phone + **VRG PRO+ VR box** (lens 42 mm, IPD dial 60–75 mm, naka-set sa 64 mm) + **RoHS Bluetooth gamepad** |
| Head tracking | Gyroscope ng phone |
| Physics | PhysX (dapat **PhysX**, hindi "None") |
| Backend | **Firebase**: Auth (login), Firestore (profile + scores), Realtime Database (signaling ng live stream) |
| Live view ng teacher | **WebRTC** — napapanood ng teacher ang nakikita ng estudyante |
| Admin website | Hiwalay na project: `monsterchef-admin` (Next.js 16 + Firebase) para sa teacher/admin at students |
| Version control | **GitHub** (private): `daniQtie/MonsterChef`, may **Git LFS** para sa malalaking file |

### Daloy ng account
1. Nagre-register ang estudyante sa **admin website**.
2. **Ina-approve** ng teacher.
3. Naglo-login ang estudyante sa game → pipili ng recipe → magluluto.
4. Pagkatapos, napupunta ang score sa Firestore; makikita ito ng teacher at puwede niyang ipadala pabalik sa estudyante kasama ang note.

---

## 3. Mga ginawa natin sa session na ito

### ✅ Code scan (bug review)
Na-scan ang core gameplay scripts. Mga nakita (hindi pa naaayos):

| # | Isyu | Bigat |
|---|---|---|
| 1 | Hindi awtomatikong naibabalik ang kutsilyo/sandok pagkatapos ng Cut/Stir → naka-lock ang galaw at camera hanggang pindutin ang Grab | Medium |
| 2 | `StirCameraLock` — hindi naibabalik nang maayos ang posisyon ng camera pagkabitaw ng tool | Medium |
| 3 | `ChopCloseUp` — ang default values ay ibinabalik ang board-slide na tinanggihan na | Medium |
| 4 | `Reticle` — naghahanap ng `GrabSystem` bawat frame (bigat sa phone) | Mababa |
| 5 | `menumanager` — walang null-check (puwedeng mag-error ang MainMenu) | Mababa |
| 6 | `RecipeManager` — `StopAllCoroutines()` sa feedback (delikado sa susunod na pagbabago) | Mababa |

### ✅ GitHub backup
- Ginawang git repository ang project, may `.gitignore` (walang `Library/`, build cache, `node_modules`) at **Git LFS** (Firebase plugins, FBX models).
- Na-push sa **private** repo: https://github.com/daniQtie/MonsterChef
- Para mag-backup ulit:
  ```bash
  git add -A && git commit -m "mensahe" && git push
  ```

### ✅ Bagong kamay — dalawang buong braso
**Dati:** isang puting kamay lang na putol sa pulso.
**Ngayon:** **dalawang realistic na braso** (Mixamo character "Remy", short sleeve) na may siko at forearm.

- **Kanang kamay** — sumusunod sa dating kamay gamit ang **IK** (natural ang yuko ng siko). Gumagana pa rin lahat ng chop, stir, at pour animation.
- **Bagong grip** — habang hawak ang **kutsilyo** o **sandok**, nakabalot ang mga daliri sa hawakan (dati, nakatutok lang ang daliri sa talim).
- **Kaliwang kamay** — pang-display at suporta: naka-idle, at umaalalay habang naghihiwa o naghahalo (nakapatong sa kawali).
- Magaan sa phone: ~1,200 vertices bawat braso, textures 1024 ASTC.
- Naka-install sa **lahat ng 4 cooking scenes**. Para i-rebuild: `Tools → Monster Chef → Build First-Person Arms (all cooking scenes)`.

**Hindi pa nasusubok:** sa totoong phone + gamepad, at ang hawak sa ibang gamit (manok, bote, plato).

### 📋 Research: graphics at assets
- **Three.js** — *hindi* inirerekomenda para sa game (rewrite ng lahat, mas mabagal sa mobile). Puwede lang sa admin website.
- **Tema:** **realistic**. Diskarte: **baked lighting** + katamtamang PBR textures (1K, 2K sa malalaking surface) para maganda pero kaya ng phone.
- **Libreng sources (CC0):** [ambientCG](https://ambientcg.com), [Poly Haven](https://polyhaven.com) para sa textures; Sketchfab (filter: Downloadable + Free) para sa models — laging tingnan ang license.
- **Iwasan:** paglipat sa URP (masisira ang chicken cross-section shader) at mabibigat na post-processing.

---

## 4. Mga susunod na gagawin (mungkahi)

1. **Test sa phone** ang bagong kamay (grab, chop, stir, serve).
2. **I-push sa GitHub** ang mga pagbabago sa kamay.
3. **Ayusin ang Bug #1 at #2** (auto-release ng tool + camera reset).
4. **I-tune ang hawak** ng manok, bote, at plato ng adobo para sa bagong kamay.
5. **Kusina — realistic na itsura:** baked lighting → bagong textures (kahoy, tile, metal) → mas magandang props.
6. **Audio at effects:** tunog ng hiwa, sizzle, kulo, at success; steam at sparkle particles.
7. **Tutorial** sa Taglish para sa unang paglalaro.

---

## 5. Mahahalagang paalala (para sa mga developer)

- **Huwag i-install ang Unity XR / OpenXR / Cardboard XR** — sasalungat sa custom stereo rig.
- **Physics backend = PhysX** (Project Settings → Physics). Kung "None", tatagos ang player sa lahat.
- **Ang mga scene ay "output"** — ang totoong source ay ang mga editor script sa `Assets/Editor/` (`Tools → Monster Chef → ...`). Kapag nag-edit ng scene nang mano-mano, baka mabura kapag na-run ulit ang script.
- **Text sa UI:** ASCII lang (`>>`, `[OK]`) — walang emoji, hindi kaya ng font.
- Mas detalyadong technical notes: tingnan ang [`CLAUDE.md`](CLAUDE.md).

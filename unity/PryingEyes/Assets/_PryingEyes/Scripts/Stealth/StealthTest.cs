#if !PE_DISTRIBUTION_BUILD
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using PryingEyes.Proc;
using PryingEyes.Testing;

namespace PryingEyes
{
    /// <summary>The bare suite: PryingEyes.exe -batchmode -autotest -stealthtest -seed N (without -nographics for the photos). It checks what a run of the wave cycle
    /// still has of the old stealth rig: the torch changes its own battery when it runs low, a battery on the floor is picked up, the ping shows the doors still to
    /// buy and the exit, the arrow follows the exit and says whether it is open; it photographs the HUD. The result is in hotel_build/furtivo/. The name stays
    /// (the suites and the manifest call it so); the other suites of the family are other flags of this same class.</summary>
    public sealed partial class StealthTest : PlayerTest
    {
        /// <summary>One class, ten suites: the flag that follows -stealthtest names the suite (knifetest, droptest... and refshot), and the
        /// bare -stealthtest is the first one. The name is what the result line and result.json say, and what the manifest calls the entry.</summary>
        protected override string Suite { get { return suite; } }
        /// <summary>The family never counted exceptions: its checks stay the ones it always had.</summary>
        protected override string ExceptionCheck { get { return null; } }
        /// <summary>The bot of the automatic run does not shoot: every shot would wake the whole floor (it used to be a flag in a list of <c>GameManager</c>).</summary>
        protected override bool HoldFire { get { return true; } }

        /// <summary>The suites time what happens by frames: no vsync and 60 per second, as <c>GameManager.Awake</c> used to set for this flag. They were written for a
        /// floor where nothing starts by itself, so the waves of the wave cycle are held (<see cref="SurvivalMode.Hold"/>): the suites that need a wave play it by hand.</summary>
        void Awake()
        {
            if (!GameManager.autoTest) return;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = 60;
            SurvivalMode.Hold(true);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Install() { InstallWhen<StealthTest>("-stealthtest"); }

        readonly string suite = Kind();

        /// <summary>The suite that the command line asks for, in the order in which Run dispatches them.</summary>
        static string Kind()
        {
            foreach (string flag in new[] { "-refshot", "-pushtest", "-gridtest", "-knifetest", "-droptest", "-booktest", "-holescan", "-alientest", "-temitest" })
                if (TestRun.Has(flag)) return flag.Substring(1);
            return "stealthtest";
        }

        /// <summary>Runs one suite of the family inside the sequence of the base class. Unity runs a nested sequence by itself and only logs what it throws, so the
        /// base class cannot see it: here the exception fails the check "sequenza completa", as it does in the sequence of any other test.</summary>
        IEnumerator RunSuite(IEnumerator suite)
        {
            while (true)
            {
                bool more;
                try { more = suite.MoveNext(); }
                catch (System.Exception e) { Debug.LogException(e); Check("sequenza completa", false); yield break; }
                if (!more) yield break;
                yield return suite.Current;
            }
        }

        static string Dir => TestPaths.Out("furtivo");
        string log;

        void Log(string s)
        {
            Debug.Log("[PryingEyes] furtivo " + s);
            File.AppendAllText(log, s + "\n");
        }

        static Camera hudCam;

        IEnumerator ReferenceShots(FloorDirector floor)
        {
            var plan = floor.cur.plan;
            // The church of the grid plan has no fixed shape (the wing plan, with its narthex and its nave side by side, is gone): the photos are taken across an opening
            // that leads into a nave (Navata), the arch from the narthex when there is one.
            Room nave = null, entrance = null;
            Opening portal = null;
            int bestScore = -1;
            foreach (var o in plan.openings)
            {
                if (o.a < 0 || o.b < 0) continue;
                var ra = plan.rooms[o.a];
                var rb = plan.rooms[o.b];
                if (ra.IsLift || rb.IsLift || (ra.kind == RoomKind.Navata) == (rb.kind == RoomKind.Navata)) continue;      // one side is the nave and the other is not
                var hall = ra.kind == RoomKind.Navata ? ra : rb;
                var other = hall == ra ? rb : ra;
                int score = (other.kind == RoomKind.Nartece ? 2 : 0) + (o.style == OpenStyle.Arco ? 1 : 0);
                if (score <= bestScore) continue;
                bestScore = score; nave = hall; entrance = other; portal = o;
            }
            if (!Check("c'e' un passaggio che porta in una navata", portal != null, "la pianta non ha una navata raggiungibile")) yield break;
            // in the wave cycle every area beyond the start is closed by a shutter until it is bought: open them all, so that the arch shows the nave behind it
            if (RoomAccessDoors.I != null) RoomAccessDoors.I.ApplySnapshot(System.Linq.Enumerable.Range(0, plan.rooms.Count), true);

            string output = System.IO.Path.GetFullPath(Dir + "/../fotorealismo");
            Directory.CreateDirectory(output);
            var pl = GameManager.I.player;
            var cam = pl.cam.GetComponent<Camera>();
            cam.cullingMask &= ~(1 << 2); // viewmodel su Ignore Raycast
            Enemy.ClearAll();
            Enemy.debugFreeze = true;
            Enemy.debugNoSense = true;
            PlayerController.holdLook = true;
            Vector3 threshold = portal.alongX ? new Vector3(portal.center, 0, portal.line) * 0.1f : new Vector3(portal.line, 0, portal.center) * 0.1f;
            Vector3 naveCenter = new Vector3(nave.CenterX, 0f, nave.CenterZ);
            Vector3 forward = portal.alongX ? Vector3.forward * Mathf.Sign(naveCenter.z - threshold.z) : Vector3.right * Mathf.Sign(naveCenter.x - threshold.x);
            Vector3 right = Vector3.Cross(Vector3.up, forward);
            Vector3 hero = threshold - forward * 1.10f - right * 1.32f;
            var monk = Enemy.Spawn(Enemy.EnemyType.Monaco, hero);
            monk.transform.rotation = Quaternion.LookRotation(-forward + right * 0.38f);

            IEnumerator Capture(string name, Vector3 position, Vector3 look, float fov)
            {
                pl.Teleport(new Vector3(position.x, 0.05f, position.z));
                pl.yaw = Mathf.Atan2(forward.x, forward.z);
                yield return new WaitForSeconds(0.45f);
                cam.transform.SetPositionAndRotation(position, Quaternion.LookRotation(look - position));
                cam.fieldOfView = fov;
                LightPool.Tick(false, position);
                GameManager.CamShot(output + "/" + name + ".png", cam, false);
            }

            yield return Capture("monaco_arco", threshold - forward * 4.12f - right * 0.45f + Vector3.up * 1.33f,
                                 threshold + forward * 1.35f + Vector3.up * 1.40f, 54f);
            yield return Capture("navata", threshold + forward * 1.25f + Vector3.up * 1.62f,
                                 naveCenter + Vector3.up * 1.9f, 60f);
            yield return Capture("monaco_dettaglio", hero - forward * 1.65f + right * 0.25f + Vector3.up * 1.52f,
                                 hero + Vector3.up * 1.49f, 50f);
            yield return Capture("monaco_laterale", threshold - forward * 4.09f - right * 2.42f + Vector3.up * 1.35f,
                                 threshold + forward * 1.25f + right * 0.34f + Vector3.up * 1.45f, 55f);
            // the sanctuary that opens on the nave, else any
            Room sanctuary = null;
            foreach (var o in plan.openings)
            {
                if (o.a < 0 || o.b < 0) continue;
                if (o.a == nave.id && plan.rooms[o.b].kind == RoomKind.Presbiterio) sanctuary = plan.rooms[o.b];
                else if (o.b == nave.id && plan.rooms[o.a].kind == RoomKind.Presbiterio) sanctuary = plan.rooms[o.a];
            }
            sanctuary = sanctuary ?? plan.Find(RoomKind.Presbiterio);
            int retableMeshes = 0;
            if (sanctuary != null)
            {
                Vector3 altar = new Vector3(sanctuary.CenterX, 0f, sanctuary.CenterZ);
                yield return Capture("presbiterio", Vector3.Lerp(naveCenter, altar, 0.46f) + Vector3.up * 1.54f,
                                     altar + Vector3.up * 1.50f, 56f);
                var glass = plan.openings.Find(o => o.a == sanctuary.id && o.style == OpenStyle.Lancetta);
                if (glass != null)
                {
                    float height = Mathf.Lerp(glass.sill, glass.top, 0.5f);
                    var window = glass.alongX ? new Vector3(glass.center * 0.1f, height, glass.line * 0.1f)
                        : new Vector3(glass.line * 0.1f, height, glass.center * 0.1f);
                    var inward = glass.alongX ? Vector3.forward * Mathf.Sign(altar.z - window.z)
                        : Vector3.right * Mathf.Sign(altar.x - window.x);
                    var beside = Vector3.Cross(Vector3.up, inward);
                    float fov = Mathf.Max(52f, 2f * Mathf.Atan((glass.top - glass.sill + 0.5f) / 6.5f) * Mathf.Rad2Deg);
                    yield return Capture("vetrata_dettaglio", window + inward * 3.4f + beside * 0.5f - Vector3.up * 0.36f, window, fov);
                }
                var retable = floor.cur.roomGo[sanctuary.id].transform.Find("Arredi/chi_pala");
                if (retable != null)
                    retableMeshes = System.Array.FindAll(retable.GetComponentsInChildren<MeshFilter>(), mf => mf.sharedMesh != null).Length;
            }
            int pews = 0;
            var props = floor.cur.roomGo[nave.id].transform.Find("Arredi");
            if (props != null)
                foreach (Transform item in props)
                    if (item.name == "chi_panca") pews++;
            var entranceKey = floor.cur.roomGo[entrance.id].transform.Find("Chiarore del nartece")?.GetComponent<Light>();
            int windows = floor.cur.lights.FindAll(light => light != null && light.cookie != null &&
                (light.name == "Luce della vetrata" || light == entranceKey)).Count;
            int bounces = floor.cur.lights.FindAll(light => light != null && light.name == "Rimbalzo della vetrata" && light.intensity > 0f).Count;
            Debug.Log($"[PryingEyes] confronto: {pews} panche in navata, foschia={(floor.cur.roomGo[nave.id].transform.Find("Foschia") != null)}, {windows} vetrate con proiezione, {bounces} rimbalzi");
            Debug.Log($"[PryingEyes] pala scolpita: {retableMeshes} mesh");
            if (entranceKey != null)
                Debug.Log($"[PryingEyes] chiarore del nartece: {entranceKey.transform.position}, intensità {entranceKey.intensity:F1}, ombre {entranceKey.shadows}");
            Check("il monaco ha le fibre e l'animatore con le sei animazioni", CheckMonkFibers(monk));
            Check("le vetrate proiettano la luce", windows > 0, windows + " vetrate");
            Check("le vetrate rimbalzano la luce", bounces > 0, bounces + " rimbalzi");
            Check("la pala scolpita del presbiterio ha le sue mesh", sanctuary == null || retableMeshes >= 3, retableMeshes + " mesh");
        }

        static bool CheckMonkFibers(Enemy monk)
        {
            var fibers = System.Array.Find(monk.GetComponentsInChildren<SkinnedMeshRenderer>(), r => r.name == "FiliSfilacciati");
            var animator = monk.GetComponentInChildren<Animator>();
            if (fibers == null || animator == null || animator.runtimeAnimatorController == null)
            {
                Debug.LogError("[PryingEyes] fibre o animatore del monaco mancanti");
                return false;
            }
            var mesh = new Mesh();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            animator.Play("Fermo", 0, 0.1f);
            animator.Update(0f);
            fibers.BakeMesh(mesh);
            var idle = mesh.vertices;
            animator.Play("Cammina", 0, 0.37f);
            animator.Update(0f);
            fibers.BakeMesh(mesh);
            var walking = mesh.vertices;
            Destroy(mesh);
            float displacement = 0f;
            for (int i = 0; i < idle.Length; i++) displacement = Mathf.Max(displacement, (walking[i] - idle[i]).sqrMagnitude);
            // sei clip (Monaco.controller): Fermo, Cammina, Colpito e Morte, piu' Attacco (la preparazione della mischia, Mischia.anim) e Incanto (la carica della magia: la vecchia clip d'attacco), le ultime due dal 13 novembre 2026 (d1f381f)
            int clips = animator.runtimeAnimatorController.animationClips.Length;
            Debug.Log($"[PryingEyes] fibre: {idle.Length} vertici, {clips} clip, spostamento fra pose {Mathf.Sqrt(displacement):F3} m");
            return clips == 6 && displacement > 0.000025f;
        }

        IEnumerator CheckAliens(Vector3 start, Vector3 dir)
        {
            var volume = FindAnyObjectByType<UnityEngine.Rendering.Volume>();
            if (volume == null || !volume.profile.TryGet(out ColorAdjustments grading))
            {
                Log("alieni: profilo di luminosità mancante");
                Check("alieni: il profilo di luminosita' c'e'", false);
                yield break;
            }
            float previous = GameSettings.Brightness;
            bool hadSetting = PlayerPrefs.HasKey("video_brightness");
            GameSettings.SetBrightness(0f);
            float low = grading.postExposure.value;
            yield return null;
            GameManager.CamShot(Dir + "/luce_minima.png", null, false);
            GameSettings.SetBrightness(1f);
            float high = grading.postExposure.value;
            yield return null;
            GameManager.CamShot(Dir + "/luce_massima.png", null, false);
            GameSettings.SetBrightness(previous);
            if (!hadSetting) PlayerPrefs.DeleteKey("video_brightness");
            yield return null;
            GameManager.CamShot(Dir + "/luce_normale.png", null, false);
            Check("luminosita': l'esposizione sale con il cursore e la nebbia e' esponenziale", high > low + 2f && RenderSettings.fog && RenderSettings.fogMode == FogMode.Exponential,
                  $"esposizione {low:F2} -> {high:F2}, nebbia {RenderSettings.fogMode}");
            Log($"luminosità: esposizione {low:F2} → {high:F2}, nebbia={RenderSettings.fogMode}");

            Enemy.debugNoSense = true;
            Torch.I.Toggle();
            foreach (var type in new[] { Enemy.EnemyType.Veglia, Enemy.EnemyType.Medusa, Enemy.EnemyType.Portachiavi })
            {
                var pos = start + dir * 3.3f + Vector3.up * (Enemy.IsFlying(type) ? 1.5f : 0f);
                var alien = Enemy.Spawn(type, pos);
                alien.transform.rotation = Quaternion.LookRotation(-dir);
                yield return new WaitForSeconds(0.45f);
                bool visible = alien.GetComponentInChildren<Renderer>() != null;
                bool weakSpot = System.Array.Exists(alien.GetComponentsInChildren<Collider>(), c => !c.isTrigger && c.CompareTag("Head"));
                var agent = alien.GetComponent<NavMeshAgent>();
                bool navigation = Enemy.IsFlying(type) ? agent == null : agent != null && agent.isOnNavMesh;
                GameManager.CamShot(Dir + "/alieno_" + type + ".png", null, false);
                alien.Damage(alien.hp + 1f, alien.AimPoint, false, false);
                Log($"{type}: modello={visible}, punto debole={weakSpot}, navigazione={navigation}, eliminato={alien.IsDead}");
                Check($"{type}: modello, punto debole, navigazione ed eliminazione", visible && weakSpot && navigation && alien.IsDead,
                      $"modello={visible}, punto debole={weakSpot}, navigazione={navigation}, eliminato={alien.IsDead}");
                Destroy(alien.gameObject);
            }
            Log(Failed == 0 ? "alieni: OK" : "alieni: ERRORE");
        }

        /// <summary>-temitest: i quattro nemici di tema nel piano vero (foto con la torcia a 3-4 m), poi i loro colpi di scena:
        /// la Maschera soffia, l'Infermiere sedativo (gambe a 55%), il Primario chiama rinforzi, il Direttore lancia tre dardi.</summary>
        IEnumerator CheckThemed(Vector3 start, Vector3 dir)
        {
            var pl = GameManager.I.player;
            Enemy.debugNoSense = true;
            if (!Torch.I.on) Torch.I.Toggle();
            var types = new[] { Enemy.EnemyType.Maschera, Enemy.EnemyType.Direttore, Enemy.EnemyType.Infermiere, Enemy.EnemyType.Primario };
            // la scena di prova parte in fondo alla sala e nel teatro li' c'e' il sipario (Tenda, nero e senza collider): qualche metro
            // piu' avanti la camera vede la sala e non la stoffa
            if (NavMesh.SamplePosition(start + dir * 2.8f, out NavMeshHit sh, 2f, NavMesh.AllAreas)) start = sh.position;
            pl.Teleport(start);
            yield return new WaitForSeconds(0.5f);
            Log($"torcia: accesa={Torch.I.on} luce={Torch.I.Lit} fascio={(Torch.I.Beam != null && Torch.I.Beam.enabled)}");
            foreach (var type in types)
            {
                var e = Enemy.Spawn(type, start + dir * (type == Enemy.EnemyType.Primario ? 4.4f : 3.6f));
                e.transform.rotation = Quaternion.LookRotation(-dir);
                yield return new WaitForSeconds(0.5f);
                bool visible = e.GetComponentInChildren<Renderer>() != null;
                bool weakSpot = System.Array.Exists(e.GetComponentsInChildren<Collider>(), c => !c.isTrigger && c.CompareTag("Head"));
                var agent = e.GetComponent<NavMeshAgent>();
                bool navigation = agent != null && agent.isOnNavMesh;
                int rends = e.GetComponentsInChildren<Renderer>().Length, lights = e.GetComponentsInChildren<Light>().Length;
                GameManager.CamShot(Dir + "/tema_" + type + ".png", null, false);
                e.transform.rotation = Quaternion.LookRotation(-dir) * Quaternion.Euler(0f, 50f, 0f);      // di tre quarti: si vedono gli accessori
                yield return new WaitForSeconds(0.2f);
                GameManager.CamShot(Dir + "/tema_" + type + "_3q.png", null, false);
                e.Damage(e.hp + 1f, e.AimPoint, false, false);
                Log($"{type}: modello={visible} ({rends} renderer, {lights} luci), punto debole={weakSpot}, navigazione={navigation}, hp={e.maxHp}, eliminato={e.IsDead}");
                Check($"{type}: modello, punto debole, navigazione ed eliminazione", visible && weakSpot && navigation && e.IsDead,
                      $"modello={visible}, punto debole={weakSpot}, navigazione={navigation}, eliminato={e.IsDead}");
                Destroy(e.gameObject);                  // il cadavere resterebbe sul posto (fuori da Enemy.All) e il prossimo ci nascerebbe sopra
                yield return null;
            }

            Enemy.ClearAll();
            Enemy.debugNoSense = false;
            // The whistle of the Mask and the call of the Primario come with the step from rest to the hunt (SetAlert): in the wave cycle an enemy is born hunting, so it never
            // takes that step. The one place where an enemy takes it in the game is the desert, where it sleeps (Doze) until the director wakes it (WakeUp): the test does the
            // same. The Mask's whistle is live there; the Primario's call has no trigger in the game today, and it is kept as code and tested this way.
            Enemy.debugFreeze = true;
            pl.invulnerable = true;
            float t0;
            Enemy Face(Enemy.EnemyType type, float dist)
            {
                var e = Enemy.Spawn(type, start + dir * dist);
                e.transform.rotation = Quaternion.LookRotation(-dir);
                return e;
            }

            // la Maschera si sveglia e soffia il fischietto
            int w0 = Enemy.statWhistles;
            var m = Face(Enemy.EnemyType.Maschera, 9f);
            t0 = Time.time;
            m.Doze();
            yield return null;
            m.WakeUp(false);
            yield return null;
            bool whistled = Enemy.statWhistles > w0;
            Log($"Maschera: fischietto={whistled} dopo {Time.time - t0:F1} s, allerta {m.alert}");
            Check("Maschera: soffia il fischietto", whistled, $"dopo {Time.time - t0:F1} s");

            // l'Infermiere ti raggiunge e la puntura ti addormenta le gambe (Sedate non fa nulla a un giocatore invulnerabile:
            // qui il giocatore e' vulnerabile per il tempo della prova, ma le punture sono 10 pf l'una)
            Enemy.ClearAll();
            yield return null;
            pl.sedT = 0f;
            pl.invulnerable = false;
            Enemy.debugFreeze = false;                  // the nurse is the one that walks: it is left as it always was
            var n = Face(Enemy.EnemyType.Infermiere, 2.0f);
            t0 = Time.time;
            while (Time.time - t0 < 9f && pl.sedT <= 0f) yield return null;
            bool sedated = pl.sedT > 0f;
            Log($"Infermiere: sedativo={sedated} dopo {Time.time - t0:F1} s (sedT={pl.sedT:F1})");
            pl.invulnerable = true;
            Enemy.debugFreeze = true;
            Check("Infermiere: il sedativo addormenta le gambe", sedated, $"sedT {pl.sedT:F1}");

            // il Primario si sveglia e chiama due infermieri (arrivano dopo qualche secondo)
            Enemy.ClearAll();
            yield return null;
            int h0 = Enemy.statHelps;
            var p = Face(Enemy.EnemyType.Primario, 9f);
            p.Doze();
            yield return null;
            p.WakeUp(false);
            yield return null;
            bool called = Enemy.statHelps > h0;
            int before = Enemy.All.Count;
            yield return new WaitForSeconds(6f);
            int after = Enemy.All.Count;
            Log($"Primario: richiamo={called}, nemici {before} -> {after}, allerta {p.alert}");
            Check("Primario: chiama i rinforzi", called && after > before, $"nemici {before} -> {after}");

            // il Direttore carica e lancia un ventaglio di tre dardi
            Enemy.ClearAll();
            yield return null;
            int b0 = Enemy.statBolts;
            var d = Face(Enemy.EnemyType.Direttore, 11f);
            t0 = Time.time;
            while (Time.time - t0 < 12f && Enemy.statBolts - b0 < 3) yield return null;
            int bolts = Enemy.statBolts - b0;
            Log($"Direttore: dardi={bolts} dopo {Time.time - t0:F1} s, sguardo a {Vector3.Angle(d.transform.forward, -dir):F0} gradi dal giocatore, allerta {d.alert}");
            Check("Direttore: lancia tre dardi", bolts >= 3, $"{bolts} dardi");

            Log(Failed == 0 ? "temi: OK" : "temi: ERRORE");
        }

        static Vector3 NavPoint(Vector3 p) => NavMesh.SamplePosition(p, out NavMeshHit h, 2f, NavMesh.AllAreas) ? h.position : p;

        bool CheckExposure()
        {
            var origin = Vector3.up * 100f;
            var lamp = new GameObject("Faretto di prova");
            lamp.transform.position = origin;
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Spot;
            light.range = 10f;
            light.spotAngle = 60f;
            light.intensity = 10f;
            LightPool.Register(light, true);
            var front = origin + Vector3.forward * 3f;
            float lit = LightPool.Exposure(front);
            float behind = LightPool.Exposure(origin - Vector3.forward * 3f);
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.position = origin + Vector3.forward * 1.5f;
            Physics.SyncTransforms();
            float occluded = LightPool.Exposure(front);
            Destroy(wall);
            Destroy(lamp);
            Log($"faretto: nel cono={lit:F2} fuori cono={behind:F2} dietro muro={occluded:F2}");
            return lit > 0f && behind == 0f && occluded == 0f;
        }

        /// <summary>Tre file: il gioco con l'HUD cosi' come lo vede la camera (dentro la foto l'HUD passa dal post-processing e viene scuro),
        /// il solo mondo e il solo HUD su fondo nero (resa fedele, come in gioco): si compongono in Python.</summary>
        static void Shot(string name)
        {
            GameManager.CamShot(Dir + "/" + name + ".png", null, true);
            GameManager.CamShot(Dir + "/" + name + "_mondo.png", null, false);
            if (hudCam == null)
            {
                var go = new GameObject("HudCam");
                go.transform.position = new Vector3(0f, 800f, 0f);
                hudCam = go.AddComponent<Camera>();
                hudCam.clearFlags = CameraClearFlags.SolidColor;
                hudCam.backgroundColor = new Color(0f, 0f, 0f, 1f);
                hudCam.nearClipPlane = 0.01f;
                hudCam.farClipPlane = 1f;
                hudCam.enabled = false;
                var d = hudCam.GetUniversalAdditionalCameraData();
                d.renderPostProcessing = false;
                d.antialiasing = AntialiasingMode.None;
            }
            GameManager.CamShot(Dir + "/" + name + "_hud.png", hudCam, true);
        }

        /// <summary>Cerca buchi nel pavimento del piano: raggi verso il basso su una griglia di 40 cm dentro ogni stanza (tranne gli ascensori,
        /// dove il pavimento e' la cabina) e lungo ogni apertura, attraverso lo spessore del muro. Un punto e' un buco se sotto non c'e' niente
        /// o se il primo appoggio e' a piu' di 25 cm sotto il pavimento. PryingEyes.exe -batchmode -nographics -autotest -stealthtest
        /// -holescan -seed N -floor N; esito in hotel_build/furtivo/buchi.txt, uscita 0 senza buchi, 1 con buchi.</summary>
        IEnumerator CheckHoles()
        {
            var fd = FloorDirector.I;
            yield return new WaitForSeconds(1.5f);
            var plan = fd.cur.plan;
            Log($"piano {fd.floor} seme {fd.runSeed}: {plan.rooms.Count} stanze, {plan.openings.Count} aperture");
            int samples = 0, holes = 0;
            var perRoom = new Dictionary<int, int>();
            var shown = new List<string>();
            bool Probe(float x, float z, string what)
            {
                samples++;
                bool ground = Physics.Raycast(new Vector3(x, 1.2f, z), Vector3.down, out RaycastHit h, 5f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore) && h.point.y > -0.25f;
                if (ground) return false;
                holes++;
                if (shown.Count < 40) shown.Add($"({x:F1},{z:F1}) {what}");
                return true;
            }
            foreach (var r in plan.rooms)
            {
                if (r.IsLift) continue;
                int bad = 0;
                for (float x = r.x0 * 0.1f + 0.35f; x < r.x1 * 0.1f - 0.34f; x += 0.4f)
                    for (float z = r.z0 * 0.1f + 0.35f; z < r.z1 * 0.1f - 0.34f; z += 0.4f)
                        if (Probe(x, z, $"stanza {r.id} {r.kind}")) bad++;
                if (bad > 0) perRoom[r.id] = bad;
            }
            foreach (var o in plan.openings)
            {
                if (o.a < 0 || o.b < 0 || o.sill >= 0.5f) continue;         // finestre e aperture sull'esterno: non si cammina
                var ra = plan.rooms[o.a];
                var rb = plan.rooms[o.b];
                if (ra.IsLift || rb.IsLift) continue;
                for (float al = o.center * 0.1f - o.width * 0.05f + 0.2f; al <= o.center * 0.1f + o.width * 0.05f - 0.19f; al += 0.4f)
                    for (float ac = o.line * 0.1f - 0.6f; ac <= o.line * 0.1f + 0.61f; ac += 0.2f)
                        Probe(o.alongX ? al : ac, o.alongX ? ac : al, $"apertura {o.style} tra {o.a} e {o.b}");
            }
            // -holeat X,Z: cosa c'e' in quel punto (stanza, appoggio sotto i piedi, collider intorno)
            var cl = System.Environment.GetCommandLineArgs();
            int ai = System.Array.IndexOf(cl, "-holeat");
            if (ai >= 0 && ai + 1 < cl.Length)
            {
                var xz = cl[ai + 1].Split(',');
                float hx = float.Parse(xz[0], System.Globalization.CultureInfo.InvariantCulture), hz = float.Parse(xz[1], System.Globalization.CultureInfo.InvariantCulture);
                var rm = fd.cur.RoomAt(new Vector3(hx, 0.5f, hz));
                Log($"punto ({hx:F1},{hz:F1}): stanza {(rm != null ? rm.id + " " + rm.kind + $" [{rm.x0 * 0.1f:F1}..{rm.x1 * 0.1f:F1}]x[{rm.z0 * 0.1f:F1}..{rm.z1 * 0.1f:F1}]" : "nessuna")}");
                for (float dz = -1.0f; dz <= 1.01f; dz += 0.5f)
                {
                    string row = "";
                    for (float dx = -1.0f; dx <= 1.01f; dx += 0.5f)
                    {
                        bool g = Physics.Raycast(new Vector3(hx + dx, 1.2f, hz + dz), Vector3.down, out RaycastHit gh, 5f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore);
                        row += g ? $" {gh.point.y,5:F2}" : "  ----";
                    }
                    Log($"  z={hz + dz:F1}: {row}");
                }
                foreach (var col in Physics.OverlapSphere(new Vector3(hx, 0.3f, hz), 1.6f, ~0, QueryTriggerInteraction.Collide))
                    Log($"  collider {col.name} ({col.GetType().Name}, strato {col.gameObject.layer}, trigger={col.isTrigger}) in {(col.transform.parent != null ? col.transform.parent.name : "-")}, limiti y {col.bounds.min.y:F2}..{col.bounds.max.y:F2}");
            }
            foreach (var s in shown) Log("buco " + s);
            foreach (var kv in perRoom) Log($"stanza {kv.Key} ({plan.rooms[kv.Key].kind}): {kv.Value} punti senza pavimento");
            Log($"punti provati {samples}, senza pavimento {holes}");

            // rete di sicurezza (FloorDirector.FallGuard): un giocatore buttato nel vuoto torna sul pavimento
            var plr = GameManager.I.player;
            bool guardOk = true;
            if (fd.cur.arrival != null)
            {
                Vector3 sp = fd.cur.arrival.spawnPoint;
                plr.invulnerable = true;
                plr.Teleport(sp);
                yield return new WaitForSeconds(1.2f);                      // il tempo di posarsi e di essere ricordato come ultimo appoggio
                plr.Teleport(new Vector3(sp.x, -60f, sp.z));
                yield return new WaitForSeconds(1.0f);
                float back = Vector3.Distance(plr.transform.position, sp);
                guardOk = plr.transform.position.y > -1f && back < 3f;
                Log($"caduta: dopo il tuffo a -60 m il giocatore e' a y={plr.transform.position.y:F1}, a {back:F1} m dall'appoggio -> {(guardOk ? "ok" : "FALLITO")}");
            }
            Check("nessun punto del piano senza pavimento", holes == 0, $"{holes} su {samples}");
            Check("la rete di sicurezza riporta sul pavimento chi cade nel vuoto", guardOk, fd.cur.arrival != null ? "" : "non provata: nessun ascensore di arrivo");
            Log(Failed == 0 ? "ESITO: ok" : "ESITO: FALLITO");
        }

        protected override IEnumerator Run()
        {
            Directory.CreateDirectory(Dir);
            bool holeScan = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-holescan") >= 0;
            bool alienTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-alientest") >= 0;
            bool themeTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-temitest") >= 0;
            bool reference = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-refshot") >= 0;
            bool knifeTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-knifetest") >= 0;
            bool dropTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-droptest") >= 0;
            bool bookTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-booktest") >= 0;
            bool gridTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-gridtest") >= 0;
            bool pushTest = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-pushtest") >= 0;
            // the floor director installs the stealth rig with the floor; the test installs itself at load, so it waits for both
            while (FloorDirector.I == null || FloorDirector.I.cur == null || FloorDirector.I.transitioning || StealthRig.I == null) yield return null;
            var gm = GameManager.I;
            if (reference)
            {
                yield return RunSuite(ReferenceShots(FloorDirector.I));
                yield break;
            }
            log = Dir + (alienTest ? "/alieni.txt" : themeTest ? "/temi.txt" : knifeTest ? "/coltello.txt" : dropTest ? "/drop.txt" : bookTest ? "/libri.txt" : gridTest ? "/griglia.txt" : pushTest ? "/spinta.txt" : holeScan ? "/buchi.txt" : "/furtivo.txt");
            File.WriteAllText(log, "");
            if (pushTest) { yield return RunSuite(CheckPush()); yield break; }
            if (gridTest) { yield return RunSuite(CheckGrid()); yield break; }
            if (knifeTest) { yield return RunSuite(CheckKnife()); yield break; }
            if (dropTest) { yield return RunSuite(CheckDrops()); yield break; }
            if (bookTest) { yield return RunSuite(CheckBooks()); yield break; }
            if (holeScan) { yield return RunSuite(CheckHoles()); yield break; }
            yield return new WaitForSeconds(2.0f);
            var fd = FloorDirector.I;
            var pl = gm.player;
            var torch = Torch.I;
            Log($"piano {fd.floor}: stanze={fd.cur.plan.rooms.Count} luci={LightPool.Count} preti={Enemy.All.Count}");
            int piles = fd.cur.root.GetComponentsInChildren<Pila>().Length;
            Log($"pile sul piano: {piles}");
            Check("ci sono pile sul piano", piles > 0, piles + " pile");
            Check("faretto: la luce misurata vale nel cono, non fuori ne' dietro un muro", CheckExposure());

            // ----- scena di prova: il corridoio o la sala piu' lunga, il giocatore a un'estremita' che guarda lungo l'asse
            Enemy.ClearAll();
            PlayerController.holdLook = true;
            pl.invulnerable = true;
            Vector3 start = Vector3.zero, dir = Vector3.forward;
            float bestLen = 0f;
            foreach (var r in fd.cur.plan.rooms)
            {
                if (r.IsLift) continue;
                bool alongX = r.W >= r.D;
                float len = (alongX ? r.W : r.D) * 0.1f;
                if (len <= bestLen) continue;
                Vector3 d = alongX ? Vector3.right : Vector3.forward;
                Vector3 s = new Vector3(r.CenterX, 0f, r.CenterZ) - d * (len * 0.5f - 1.4f);
                if (!NavMesh.SamplePosition(s, out NavMeshHit nh, 2f, NavMesh.AllAreas)) continue;
                s = nh.position;
                if (Physics.Raycast(s + Vector3.up * 1.4f, d, out RaycastHit rh, 40f, HotelNav.EnvMask, QueryTriggerInteraction.Ignore) && rh.distance < 14f) continue;
                bestLen = len; start = s; dir = d;
            }
            Log($"scena di prova: lunghezza {bestLen:F1} m, da ({start.x:F1},{start.z:F1}) verso ({dir.x:F0},{dir.z:F0})");
            if (!Check("una stanza lunga almeno 14 m per la scena di prova", bestLen >= 14f, $"{bestLen:F1} m")) { Log("nessuna stanza abbastanza lunga: prova interrotta"); yield break; }
            pl.Teleport(start);
            pl.yaw = Mathf.Atan2(dir.x, dir.z);
            pl.pitch = 0f;
            Enemy.debugFreeze = true;
            yield return new WaitForSeconds(0.6f);
            if (alienTest)
            {
                yield return RunSuite(CheckAliens(start, dir));
                yield break;
            }
            if (themeTest)
            {
                yield return RunSuite(CheckThemed(start, dir));
                yield break;
            }

            // ----- 3) torcia: scarica e cambio pila
            Enemy.ClearAll();
            yield return null;
            torch.charge = 0.02f; torch.spares = 2;
            if (!torch.on) torch.Toggle();
            float c0 = Time.time;
            bool swapSeen = false;
            while (Time.time - c0 < 8f)
            {
                if (torch.Swapping) swapSeen = true;
                yield return null;
            }
            Log($"torcia: pila a 2% -> cambio visto={swapSeen} carica={torch.charge:F2} scorte={torch.spares} accesa={torch.on}");
            Check("torcia: a pila scarica la cambia da sola", swapSeen && torch.on && torch.charge > 0.95f && torch.spares == 1,
                  $"cambio visto={swapSeen}, carica {torch.charge:F2}, scorte {torch.spares}, accesa={torch.on}");
            torch.charge = 0.12f;
            yield return new WaitForSeconds(0.5f);
            Shot("torcia_pila_bassa");
            torch.charge = 1f;
            // pila a terra davanti a noi
            {
                Vector3 pp = start + dir * 1.6f;
                var pila = Pila.Make(pp, 30f, fd.cur.root.transform);
                int before = torch.spares;
                yield return null;
                pl.pitch = 0.5f;
                yield return new WaitForSeconds(0.3f);
                Shot("pila_a_terra");
                pila.Use();
                yield return null;
                Log($"pila: raccolta -> scorte {before} -> {torch.spares}");
                Check("una pila a terra si raccoglie", torch.spares == before + 1, $"scorte {before} -> {torch.spares}");
                pl.pitch = 0f;
            }
            torch.spares = 1;
            if (!torch.on) torch.Toggle();

            // ----- ping e freccia: nel ciclo a ondate il ping segna le aree ancora da comprare (le porte a pagamento) e l'uscita
            pl.invulnerable = true;
            var guide = Guide.I;
            bool ok = guide.TryPing();
            bool cooldown = !guide.TryPing();
            float pingT0 = Time.time;
            yield return new WaitForSeconds(0.25f);
            Shot("ping_onda");
            yield return new WaitForSeconds(2.8f);
            // l'onda fa 38 m/s e il segnale compare quando ci arriva: su un piano grande il piu' lontano e' a oltre 120 m
            // (3 s fissi bastavano solo ai piani piccoli): si aspetta che compaiano tutti, al massimo 8 s dal lancio
            while (Time.time - pingT0 < 8f && guide.marks.Exists(m => !m.shown)) yield return null;
            int shown = 0; float farMark = 0f;
            foreach (var m in guide.marks) { if (m.shown) shown++; farMark = Mathf.Max(farMark, Vector3.Distance(m.pos, pl.transform.position)); }
            int doorsToBuy = 0;
            if (RoomAccessDoors.I != null)
                foreach (var door in RoomAccessDoors.I.Doors)
                    if (door.TargetRoom >= 0) doorsToBuy++;
            Log($"ping: lanciato={ok} segnali={guide.marks.Count} mostrati={shown} (porte da comprare {doorsToBuy}, il segnale piu' lontano e' a {farMark:F0} m, letti {Time.time - pingT0:F1} s dopo il lancio)");
            Shot("ping_segnali");
            var arrowLabel = System.Array.Find(gm.hud.GetComponentsInChildren<UnityEngine.UI.Text>(), label => label.name == "TestoAscensore");
            bool sealedArrow = arrowLabel != null && arrowLabel.text.Contains("sigillato");
            Check("il ping parte e il secondo e' respinto dall'attesa", ok && cooldown, $"lanciato={ok}, secondo respinto={cooldown}");
            Check("il ping mostra le porte da comprare e l'uscita", doorsToBuy > 0 && shown == doorsToBuy + 1, $"{shown} segnali su {doorsToBuy + 1}");
            Check("la freccia dice che l'ascensore e' sigillato", !fd.ExitOpen && sealedArrow);
            // la terza ondata apre l'uscita: qui la apre lo stesso punto d'ingresso del regista; il ping e' di nuovo libero e rilancia
            fd.SurvivalExitReady();
            guide.ClearMarks();
            bool again = guide.TryPing();
            pingT0 = Time.time;
            yield return new WaitForSeconds(0.35f);
            while (Time.time - pingT0 < 8f && guide.marks.Exists(m => !m.shown)) yield return null;
            bool updated = again && guide.marks.Count == doorsToBuy + 1 && guide.marks.Exists(m => m.kind == 2) && !guide.marks.Exists(m => m.kind == 1);
            bool openArrow = arrowLabel != null && arrowLabel.text.StartsWith("ascensore") && !arrowLabel.text.Contains("sigillato");
            Log($"uscita aperta: ascensore aperto={fd.ExitOpen}, ping aggiornato={updated}, freccia aggiornata={openArrow}");
            Shot("uscita_aperta");
            Check("quando il regista apre l'uscita l'ascensore si apre", fd.ExitOpen && fd.cur.exit.unlocked);
            Check("il ping e la freccia si aggiornano", updated && openArrow, $"ping aggiornato={updated}, freccia aggiornata={openArrow}");

            Log(Failed == 0 ? "fine: OK" : "fine: ERRORE");
        }
    }
}
#endif

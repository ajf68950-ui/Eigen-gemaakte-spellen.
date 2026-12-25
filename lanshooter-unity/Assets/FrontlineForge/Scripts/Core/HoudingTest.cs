using System.Collections;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Controle van de houdingen: FrontlineForge.exe -autoplay arena -bots 0 -houdingen -shots C:\map
    /// Zet soldaten in elke houding neer, kijkt of het trefvlak op de server op de juiste plek
    /// zit en laat daarna de eigen speler hurken, liggen en leunen.
    /// </summary>
    public static class HoudingTest
    {
        static readonly (string name, float low, float lean)[] Poses =
        {
            ("staan", 0, 0), ("links", 0, -1), ("rechts", 0, 1), ("hurken", 1, 0), ("hurken-rechts", 1, 1), ("bijna-liggen", 1.5f, 0), ("liggen", 2, 0),
        };

        public static IEnumerator Run(ClientGame g, string dir)
        {
            float until = Time.time + 15f;
            while (g.Player == null && Time.time < until) yield return null;
            var p = g.Player;
            if (p == null) { Debug.LogError("[Houding] Geen speler."); yield break; }
            yield return new WaitForSeconds(1f);

            // --- soldaten op een rij, weg van de map zodat er niets in de weg staat
            p.enabled = false;
            var root = new GameObject("Houdingen").transform;
            root.position = p.transform.position + Vector3.up * 60f;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.transform.SetParent(root, false);
            floor.transform.localPosition = new Vector3(0, -0.05f, 0); floor.transform.localScale = new Vector3(16, 0.1f, 8);
            floor.GetComponent<Renderer>().sharedMaterial = MatLib.Solid(new Color(0.45f, 0.45f, 0.42f), 0.1f);
            var rigs = new CharacterRig[Poses.Length];
            for (int i = 0; i < Poses.Length; i++)
            {
                var spot = new GameObject(Poses[i].name).transform;
                spot.SetParent(root, false);
                spot.localPosition = new Vector3((i - (Poses.Length - 1) / 2f) * 1.6f, 0, 0);
                rigs[i] = CharacterRig.Create(spot, CharacterData.Decode(Settings.CharacterCode), Weapons.Default);
                rigs[i].Low = Poses[i].low; rigs[i].Lean = Poses[i].lean;
            }
            yield return new WaitForSeconds(0.5f);
            int bad = 0;
            for (int i = 0; i < rigs.Length; i++) bad += Check(rigs[i], Poses[i].name);
            Debug.Log(bad == 0 ? "[Houding] Trefvlakken kloppen." : $"[Houding] FOUT: {bad} punten van het model worden niet goed geraakt.");

            var cam = g.Cam.transform;
            g.Cam.fieldOfView = 50f;
            yield return View(cam, root, new Vector3(0, 1.6f, 9f), dir, "h1-voor");
            yield return View(cam, root, new Vector3(-6.5f, 2.2f, 6f), dir, "h2-schuin");
            yield return View(cam, root, new Vector3(3.2f, 0.9f, 3.2f), dir, "h3-dichtbij", new Vector3(4f, 0.3f, 0));
            yield return View(cam, root, new Vector3(8.5f, 0.8f, 0f), dir, "h4-zijkant", new Vector3(4.8f, 0.4f, -0.4f));
            Object.Destroy(root.gameObject);

            // --- de eigen speler
            p.enabled = true;
            foreach (bool third in new[] { false, true })
            {
                p.SetThirdPerson(third);
                foreach (var (name, low, lean) in Poses)
                {
                    if (low > 1f && low < 2f) continue;
                    p.TestStance = (int)low; p.TestLean = lean;
                    yield return new WaitForSeconds(1.2f);
                    var eye = p.EyePosition - p.transform.position;
                    Debug.Log($"[Houding] {name}: houding {p.Stance}, ooghoogte {eye.y:0.00}, opzij {Vector3.Dot(eye, p.transform.right):0.00}, romphoogte {p.Cc.height:0.00}");
                    AutoTest.Shot(dir, (third ? "derde-" : "eerste-") + name);
                    yield return null;
                }
            }

            // --- liggend rondjes draaien: benen mogen nergens door een muur
            p.TestLean = 0; p.TestStance = 2;
            float least = float.MaxValue;
            yield return new WaitForSeconds(1.5f);
            foreach (float turn in new[] { 90f, -90f })
            {
                p.TestTurn = turn;      // zoals met de muis, dus met de rem op draaien
                for (float t = 0; t < 4f; t += Time.deltaTime)
                {
                    yield return null;
                    least = Mathf.Min(least, p.RoomBehind(p.Yaw));
                }
            }
            p.TestTurn = 0f;
            Debug.Log($"[Houding] {(least < BodyPose.ProneBehind - 0.16f ? "FOUT: " : "")}Liggend rondgedraaid, minste ruimte achter: {least:0.00} m (nodig {BodyPose.ProneBehind:0.00}, 0.15 speling).");
            p.TestStance = 0;
            yield return new WaitForSeconds(1.2f);
            Debug.Log($"[Houding] Weer opgestaan: houding {p.Stance}.");
        }

        static IEnumerator View(Transform cam, Transform root, Vector3 from, string dir, string name, Vector3? at = null)
        {
            cam.position = root.position + from;
            cam.LookAt(root.position + (at ?? new Vector3(0, 0.8f, 0)));
            yield return null;
            AutoTest.Shot(dir, name);
            yield return null; yield return null;
        }

        /// <summary>Schiet vanaf vier kanten op hoofd, borst en heup van het model.</summary>
        static int Check(CharacterRig rig, string name)
        {
            int bad = 0;
            var feet = rig.transform.position;
            var body = new BodyPose(rig.Low, rig.Lean, rig.transform.eulerAngles.y);
            Transform hips = rig.transform.Find("Heup"), spine = hips.Find("Rug"), head = spine.Find("Hoofd");
            var parts = new[]
            {
                ("hoofd", head.TransformPoint(0, 0.17f, 0.01f), true),
                ("borst", spine.TransformPoint(0, 0.3f, 0), false),
                ("heup", hips.position, false),
                ("linkerknie", hips.Find("BovenbeenL/OnderbeenL").position, false),
                ("rechterknie", hips.Find("BovenbeenR/OnderbeenR").position, false),
            };
            foreach (var (part, point, isHead) in parts)
                foreach (var side in new[] { Vector3.forward, Vector3.left, Vector3.right, Vector3.up })
                {
                    if (side == Vector3.up && !isHead) continue;
                    var from = point + side * 5f;
                    bool hit = body.RayHits(from, -side, feet, out _, out bool headshot);
                    bool behindHead = !isHead && headshot && rig.Low > 1.2f;    // liggend zit het hoofd ervoor
                    if (hit && (headshot == isHead || behindHead)) continue;
                    bad++;
                    Debug.LogWarning($"[Houding] {name}: {part} vanaf {side}: raak {hit}, hoofd {headshot}, punt {(point - feet).ToString("F2")}");
                }
            return bad;
        }
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// De eigen speler: lopen, sprinten, hurken, springen, kijken, 1e/3e persoon
    /// (V / d-pad omhoog), richten en schieten. Beweging wordt lokaal gedaan
    /// (voelt direct) en 30x per seconde naar de server gestuurd; de server
    /// beslist over treffers, schade en munitie.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        const float WalkSpeed = 4.2f, SprintSpeed = 6.4f, CrouchSpeed = 2.0f, AimSpeed = 2.6f;
        const float JumpSpeed = 4.6f, Gravity = 16f;
        static readonly Vector3 ThirdOffset = new Vector3(0.55f, 0.12f, -1.9f);   // over de rechterschouder

        public ClientGame Game;
        public CharacterController Cc { get; private set; }
        public CharacterRig Rig { get; private set; }
        public float Yaw, Pitch;
        public bool Crouching { get; private set; }
        public bool Aiming { get; private set; }
        public bool ThirdPerson { get; private set; }
        public Vector3 Velocity => _vel;

        // Wapen (client-kant voorspelling; server corrigeert met SAmmo)
        public string WeaponId { get; private set; }
        public int Mag, Reserve;
        /// <summary>Overdrive: munitie per wapen dat je hebt.</summary>
        public readonly Dictionary<string, int> Ammo = new Dictionary<string, int>();
        public int Seq => _seq;
        bool Has(Power p) => Game.HasPower(p);
        public float ReloadUntil;
        float _nextFire, _recoil, _fovNow, _eyeH = 1.64f, _bobT, _stepT;
        bool _triggerWasDown;
        int _seq;
        Vector3 _vel;
        Camera _cam;
        Transform _vmRoot;
        GameObject _vmWeapon, _vmFlash, _rigFlash;
        float _flashUntil;
        Vector2 _sway;

        public static PlayerController Create(ClientGame game, Camera cam, Vector3 pos, float yaw, CharacterData character, string weapon)
        {
            var go = new GameObject("IkZelf");
            go.layer = 2;   // Ignore Raycast: eigen kogels en camera gaan er doorheen
            go.transform.position = pos;
            var pc = go.AddComponent<PlayerController>();
            pc.Game = game;
            pc._cam = cam;
            pc.Cc = go.AddComponent<CharacterController>();
            pc.Cc.height = 1.8f; pc.Cc.radius = 0.32f; pc.Cc.center = new Vector3(0, 0.9f, 0);
            pc.Cc.stepOffset = 0.35f; pc.Cc.slopeLimit = 50f; pc.Cc.skinWidth = 0.04f; pc.Cc.minMoveDistance = 0f;
            pc.Yaw = yaw;
            pc.ThirdPerson = Settings.ThirdPerson;
            pc.Rig = CharacterRig.Create(go.transform, character, weapon);
            pc.Rig.UseMeasuredVelocity = false;
            pc._vmRoot = new GameObject("Viewmodel").transform;
            pc._vmRoot.SetParent(cam.transform, false);
            pc.SetWeapon(weapon, Weapons.Get(weapon).Mag, Weapons.Get(weapon).Reserve);
            pc._fovNow = Settings.Fov;
            pc.ApplyView();
            return pc;
        }

        void OnDestroy()
        {
            if (_vmRoot != null) Destroy(_vmRoot.gameObject);
        }

        public void SetWeapon(string id, int mag, int reserve)
        {
            Mag = mag; Reserve = reserve; ReloadUntil = 0;
            if (WeaponId == id && _vmWeapon != null) return;
            WeaponId = id;
            if (_vmWeapon != null) Destroy(_vmWeapon);
            _vmWeapon = WeaponModels.Build(id, _vmRoot, true);
            _vmFlash = WeaponModels.MuzzleFlash(_vmWeapon.transform.Find("Monding"));
            Rig.SetWeapon(id);
            _rigFlash = null;
            foreach (var t in Rig.GetComponentsInChildren<Transform>())
                if (t.name == "Monding") { _rigFlash = WeaponModels.MuzzleFlash(t); break; }
        }

        public void Teleport(Vector3 pos, float yaw)
        {
            Cc.enabled = false;
            transform.position = pos;
            Cc.enabled = true;
            Yaw = yaw; Pitch = 0; _vel = Vector3.zero;
        }

        void ApplyView()
        {
            Rig.SetVisible(ThirdPerson);
            if (_vmRoot != null) _vmRoot.gameObject.SetActive(!ThirdPerson);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            var def = Weapons.Get(WeaponId);

            if (GameInput.SwitchCameraPressed)
            {
                ThirdPerson = !ThirdPerson;
                Settings.ThirdPerson = ThirdPerson;
                ApplyView();
            }

            // Kijken
            Aiming = GameInput.AimHeld && Time.time >= ReloadUntil;
            float zoomFactor = Aiming ? def.ZoomFov / Settings.Fov : 1f;
            var look = GameInput.Look(dt, zoomFactor);
            _sway = Vector2.Lerp(_sway, look, 1f - Mathf.Exp(-12f * dt));
            Yaw += look.x;
            Pitch = Mathf.Clamp(Pitch - look.y, -85f, 85f);
            // terugslag zakt langzaam terug
            float back = Mathf.Min(_recoil, dt * 8f);
            _recoil -= back;
            Pitch += back * 0.6f;

            // Lopen
            Crouching = GameInput.CrouchHeld;
            var input = GameInput.Move;
            bool sprint = GameInput.SprintHeld && input.y > 0.3f && !Crouching && !Aiming;
            float speed = Crouching ? CrouchSpeed : Aiming ? AimSpeed : sprint ? SprintSpeed : WalkSpeed;
            bool arena = Modes.Arena;
            if (arena) sprint = false;
            var wish = Quaternion.Euler(0, Yaw, 0) * new Vector3(input.x, 0, input.y) * speed;
            bool grounded = Cc.isGrounded;
            Vector3 flat;
            if (arena) flat = MoveArena(input, grounded, dt);
            else
            {
            float accel = grounded ? 14f : 3f;
            flat = new Vector3(_vel.x, 0, _vel.z);
            flat = Vector3.MoveTowards(flat, wish, accel * speed * dt);
            _vel.x = flat.x; _vel.z = flat.z;
            if (grounded && _vel.y < 0) _vel.y = -2f;
            if (grounded && GameInput.JumpPressed && !Crouching) _vel.y = JumpSpeed;
            _vel.y -= Gravity * dt;
            }
            Cc.height = Crouching ? 1.25f : 1.8f;
            Cc.center = new Vector3(0, Cc.height / 2f, 0);
            var hitSide = Cc.Move(_vel * dt);
            if (arena)
            {
                // Tegen een muur of plafond: die snelheid ben je kwijt (anders blijf je plakken).
                if ((hitSide & CollisionFlags.Sides) != 0) { var v = Cc.velocity; _vel.x = v.x; _vel.z = v.z; }
                if ((hitSide & CollisionFlags.Above) != 0 && _vel.y > 0) _vel.y = 0;
            }
            transform.rotation = Quaternion.Euler(0, Yaw, 0);

            // Voetstappen
            if (grounded && flat.magnitude > 2.5f && !Crouching)
            {
                _stepT += dt * flat.magnitude;
                if (_stepT > 2.2f) { _stepT = 0; Sfx.Play(Sfx.Step, transform.position, 0.35f); }
            }

            // Herladen
            if (ReloadUntil > 0 && Time.time >= ReloadUntil)
            {
                int take = Mathf.Min(def.Mag - Mag, Reserve);
                Mag += take; Reserve -= take; ReloadUntil = 0;
            }
            if (arena) { if (ArenaWeapons()) def = Weapons.Get(WeaponId); }
            else if (GameInput.ReloadPressed) TryReload(def);

            // Schieten
            bool trigger = GameInput.FireHeld;
            if (trigger && (def.Auto || !_triggerWasDown) && Time.time >= _nextFire && ReloadUntil <= 0 && !sprint)
            {
                if (Mag <= 0) { Sfx.Play2D(Sfx.Click, 0.6f); if (!arena) TryReload(def); _nextFire = Time.time + 0.3f; }
                else Shoot(def, flat.magnitude, grounded);
            }
            _triggerWasDown = trigger;

            if (Time.time > _flashUntil)
            {
                if (_vmFlash != null) _vmFlash.SetActive(false);
                if (_rigFlash != null) _rigFlash.SetActive(false);
            }

            // Lichaam
            Rig.Pitch = Pitch; Rig.Crouch = Crouching; Rig.Aiming = Aiming; Rig.Alive = true;
            Rig.Velocity = _vel;
        }

        // ------------------------------------------------------------ Overdrive

        /// <summary>
        /// Snelle beweging: hard lopen, weinig remmen in de lucht en bijsturen tijdens een
        /// sprong. Springknop vasthouden = meteen weer springen, zo houd je je snelheid.
        /// </summary>
        Vector3 MoveArena(Vector2 input, bool grounded, float dt)
        {
            float max = (Crouching ? ArenaRules.CrouchSpeed : ArenaRules.Speed) * (Has(Power.Turbo) ? ArenaRules.TurboSpeed : 1f);
            var wish = Quaternion.Euler(0, Yaw, 0) * new Vector3(input.x, 0, input.y);
            float want = wish.magnitude * max;
            var dir = want > 0.01f ? wish.normalized : Vector3.zero;
            var flat = new Vector3(_vel.x, 0, _vel.z);
            bool jump = grounded && _vel.y <= 0.1f && GameInput.JumpHeld;
            bool onFloor = grounded && _vel.y <= 0.1f && !jump;
            if (onFloor)
            {
                float sp = flat.magnitude;
                if (sp > 0.01f) flat *= Mathf.Max(0, sp - Mathf.Max(sp, 3f) * ArenaRules.Friction * dt) / sp;
            }
            float add = want - Vector3.Dot(flat, dir);
            if (add > 0) flat += dir * Mathf.Min(add, (onFloor ? ArenaRules.GroundAccel : ArenaRules.AirAccel) * want * dt);
            if (!onFloor && dir != Vector3.zero)
            {
                // Bijsturen in de lucht zonder snelheid te verliezen
                float sp = flat.magnitude;
                if (sp > 0.5f && Vector3.Dot(flat, dir) > 0) flat = Vector3.RotateTowards(flat, dir * sp, ArenaRules.AirControl * dt, 0f);
            }
            flat = Vector3.ClampMagnitude(flat, ArenaRules.MaxSpeed);
            _vel.x = flat.x; _vel.z = flat.z;
            if (onFloor && _vel.y < 0) _vel.y = -3f;
            if (jump) { _vel.y = ArenaRules.Jump; Sfx.Play(Sfx.Jump, transform.position, 0.4f); }
            _vel.y = Mathf.Max(_vel.y - ArenaRules.Gravity * dt, -30f);
            return flat;
        }

        /// <summary>Klap van een ontploffing.</summary>
        public void Push(Vector3 v)
        {
            if (_vel.y < 0) _vel.y = 0;
            _vel += v;
            _vel.y = Mathf.Min(_vel.y, 13f);
        }

        /// <summary>Wapen wisselen met 1-6, muiswiel, Q/E of LB/RB. true = gewisseld.</summary>
        bool ArenaWeapons()
        {
            if (_wantWeapon != null)
            {
                var id = _wantWeapon;
                if (Ammo.ContainsKey(id)) { _wantWeapon = null; if (!GameInput.FireHeld) return SwitchTo(id, false); }
                else if (Time.time > _wantUntil) _wantWeapon = null;
            }
            int slot = GameInput.WeaponSlot, cycle = GameInput.WeaponCycle;
            var order = Weapons.ArenaOrder;
            if (slot > 0) return SwitchTo(order[slot - 1], true);
            if (cycle != 0)
            {
                int at = System.Array.IndexOf(order, WeaponId);
                for (int i = 1; i < order.Length; i++)
                {
                    var id = order[((at + cycle * i) % order.Length + order.Length) % order.Length];
                    if (Ammo.TryGetValue(id, out int n) && n > 0) return SwitchTo(id, false);
                }
                return false;
            }
            if (Mag <= 0 && Time.time >= _nextFire - 0.05f) return SwitchTo(BestWeapon(), false);   // leeg: beste ander wapen
            return false;
        }

        string BestWeapon()
        {
            foreach (var id in new[] { "rocket", "rifle", "shotgun", "smg", "sniper" })
                if (Ammo.TryGetValue(id, out int n) && n > 0) return id;
            return Weapons.ArenaStart;
        }

        bool SwitchTo(string id, bool click)
        {
            if (id == WeaponId) return false;
            if (!Ammo.TryGetValue(id, out int n) || n <= 0) { if (click) Sfx.Play2D(Sfx.Click, 0.4f); return false; }
            Ammo[WeaponId] = Mag;
            float wait = Mathf.Clamp(_nextFire - Time.time, ArenaRules.SwitchTime, 0.5f) + 0.02f;
            SetWeapon(id, n, 0);
            _nextFire = Time.time + wait;
            _vmRoot.localPosition += Vector3.down * 0.25f;   // komt van onderen in beeld
            Game.SendWeapon(id);
            Sfx.Play2D(Sfx.Click, 0.4f);
            return true;
        }

        /// <summary>Stand van de server. lastSeq = laatste schot dat hij al heeft geteld.</summary>
        public void SetArena(Dictionary<string, int> ammo, string serverWeapon, int lastSeq)
        {
            bool spawnState = Ammo.Count == 0;
            Ammo.Clear();
            foreach (var kv in ammo) Ammo[kv.Key] = kv.Value;
            if (!Ammo.TryGetValue(WeaponId, out int n)) { SetWeapon(serverWeapon, Ammo[serverWeapon], 0); return; }
            if (WeaponId == Weapons.ArenaStart) Mag = n;
            else if (WeaponId == serverWeapon || spawnState) Mag = Mathf.Max(0, n - Mathf.Clamp(_seq - lastSeq, 0, 10));
        }

        /// <summary>Nieuw wapen opgepakt: meteen in de hand, behalve als je net aan het schieten bent.</summary>
        public void PickedWeapon(string id)
        {
            if (GameInput.FireHeld || Ammo.ContainsKey(id)) return;
            _wantWeapon = id; _wantUntil = Time.time + 0.5f;
        }
        string _wantWeapon; float _wantUntil;

        void TryReload(WeaponDef def)
        {
            if (ReloadUntil > 0 || Mag >= def.Mag || Reserve <= 0) return;
            ReloadUntil = Time.time + def.Reload;
            Game.SendReload();
            Sfx.Play(Sfx.Reload, transform.position, 0.6f);
        }

        void Shoot(WeaponDef def, float moveSpeed, bool grounded)
        {
            if (!Modes.Arena || WeaponId != Weapons.ArenaStart) Mag--;
            _nextFire = Time.time + def.Interval / (Modes.Arena && Has(Power.Turbo) ? ArenaRules.TurboFire : 1f);
            Vector3 eye = EyePosition;
            // Richtpunt: waar het midden van het scherm naar kijkt (ook in 3e persoon)
            var camRay = new Ray(_cam.transform.position, _cam.transform.forward);
            Vector3 aimPoint = camRay.GetPoint(def.Range);
            int mask = ~((1 << 2) | (1 << MapKit.LayerTier2));
            if (Physics.Raycast(camRay, out var ch, def.Range, mask, QueryTriggerInteraction.Ignore) && ch.distance > 0.5f) aimPoint = ch.point;
            Vector3 dir = (aimPoint - eye).normalized;

            float spread = Aiming ? def.SpreadAim : def.SpreadHip;
            if (!Modes.Arena)
            {
                spread += Mathf.Clamp01(moveSpeed / 6f) * (Aiming ? 0.6f : 1.6f);
                if (!grounded) spread += 3f;
                if (Crouching) spread *= 0.7f;
            }
            else if (WeaponId == "shotgun") spread = 0f;   // hagel wordt hieronder verdeeld, zelfde als op de server
            dir = Quaternion.AngleAxis(Random.Range(0f, 360f), dir) * Quaternion.AngleAxis(Random.Range(0f, spread * 0.5f), Vector3.Cross(dir, Vector3.up).normalized) * dir;

            Game.SendFire(++_seq, eye, dir);

            // Effecten (lokaal meteen, server stuurt de rest naar anderen)
            Vector3 end = eye + dir * def.Range;
            if (Physics.Raycast(eye, dir, out var hit, def.Range, mask, QueryTriggerInteraction.Ignore)) end = hit.point;
            var flash = ThirdPerson ? _rigFlash : _vmFlash;
            Vector3 muzzle = flash != null ? flash.transform.position : eye;
            if (flash != null) { flash.SetActive(true); flash.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360f)); }
            _flashUntil = Time.time + 0.045f;
            if (WeaponId == "shotgun")
            {
                for (int i = 0; i < ArenaRules.Pellets; i++)
                {
                    var pd = Weapons.Pellet(dir, _seq, i, def.SpreadHip);
                    bool ph = Physics.Raycast(eye, pd, out var pHit, def.Range, mask, QueryTriggerInteraction.Ignore);
                    Fx.Tracer(muzzle, ph ? pHit.point : eye + pd * def.Range);
                    if (ph) Fx.Impact(pHit.point, pHit.normal);
                }
            }
            else if (WeaponId != "rocket")   // de raket zelf komt van de server
            {
                Fx.Tracer(muzzle, end);
                if (hit.collider != null) Fx.Impact(hit.point, hit.normal);
            }
            Sfx.Play(Sfx.Shot(WeaponId), eye, 0.9f);
            _recoil += def.Kick * Mathf.Rad2Deg * (Aiming ? 0.6f : 1f);
            Pitch -= def.Kick * Mathf.Rad2Deg * (Aiming ? 0.6f : 1f);
            Yaw += Random.Range(-0.25f, 0.25f) * def.Kick * Mathf.Rad2Deg;
        }

        public Vector3 MuzzlePosition
        {
            get { var f = ThirdPerson ? _rigFlash : _vmFlash; return f != null ? f.transform.position : EyePosition; }
        }

        public Vector3 EyePosition => transform.position + Vector3.up * _eyeH;

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            _eyeH = Mathf.MoveTowards(_eyeH, ServerGame.EyeHeight(Crouching), dt * 3f);
            var def = Weapons.Get(WeaponId);
            var rot = Quaternion.Euler(Pitch, Yaw, 0);
            Vector3 eye = EyePosition;

            if (ThirdPerson)
            {
                Vector3 want = eye + rot * ThirdOffset;
                Vector3 dirTo = want - eye;
                int mask = ~((1 << 2) | (1 << MapKit.LayerTier2));
                if (Physics.SphereCast(eye, 0.2f, dirTo.normalized, out var hit, dirTo.magnitude, mask, QueryTriggerInteraction.Ignore))
                    want = eye + dirTo.normalized * Mathf.Max(0.2f, hit.distance - 0.05f);
                _cam.transform.SetPositionAndRotation(want, rot);
            }
            else _cam.transform.SetPositionAndRotation(eye, rot);

            bool scope = Aiming && WeaponId == "sniper" && !ThirdPerson;
            float targetFov = Aiming ? def.ZoomFov : Settings.Fov;
            if (ThirdPerson && Aiming) targetFov = Mathf.Max(def.ZoomFov, Settings.Fov - 20f);
            _fovNow = Mathf.Lerp(_fovNow, targetFov, 1f - Mathf.Exp(-14f * dt));
            _cam.fieldOfView = scope ? def.ZoomFov : _fovNow;

            // Viewmodel: heup / richten, zwaaien, deinen, terugslag
            if (_vmRoot != null && !ThirdPerson)
            {
                _vmRoot.gameObject.SetActive(!scope);
                float speed = new Vector3(_vel.x, 0, _vel.z).magnitude;
                _bobT += dt * speed * 1.9f;
                Vector3 hip = new Vector3(0.17f, -0.2f, 0.33f);
                Vector3 ads = new Vector3(0f, -0.125f, 0.24f);
                if (WeaponId == "rocket") { hip = new Vector3(0.2f, -0.24f, 0.3f); ads = new Vector3(0.14f, -0.2f, 0.28f); }
                else if (WeaponId == "shotgun") ads = new Vector3(0f, -0.112f, 0.24f);
                if (WeaponId == "pistol") { hip = new Vector3(0.16f, -0.17f, 0.36f); ads = new Vector3(0, -0.082f, 0.3f); }
                Vector3 pos = Vector3.Lerp(hip, ads, Aiming ? 1f : 0f);
                pos += new Vector3(Mathf.Sin(_bobT) * 0.012f, Mathf.Abs(Mathf.Cos(_bobT)) * 0.01f, 0) * (Aiming ? 0.2f : 1f);
                pos += new Vector3(-_sway.x * 0.002f, -_sway.y * 0.002f, 0);
                pos.z -= Mathf.Min(_recoil, 4f) * 0.012f;
                if (ReloadUntil > 0) pos += new Vector3(0, -0.12f, 0);
                _vmRoot.localPosition = Vector3.Lerp(_vmRoot.localPosition, pos, 1f - Mathf.Exp(-18f * dt));
                _vmRoot.localRotation = Quaternion.Euler(-_recoil * 1.5f + (ReloadUntil > 0 ? 25f : 0f), 0, ReloadUntil > 0 ? -20f : 0f);
            }
        }
    }

    /// <summary>Kogelsporen en inslagen, met een kleine pool.</summary>
    public static class Fx
    {
        static Material _tracerMat, _impactMat;
        static Mesh _impactMesh;

        public static void Tracer(Vector3 from, Vector3 to)
        {
            if (_tracerMat == null) _tracerMat = MatLib.Glow(new Color(1f, 0.85f, 0.55f));
            var go = new GameObject("spoor");
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = _tracerMat;
            lr.positionCount = 2;
            lr.SetPosition(0, from + (to - from).normalized * 0.4f);
            lr.SetPosition(1, to);
            lr.startWidth = 0.02f; lr.endWidth = 0.008f;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.Destroy(go, 0.04f);
        }

        public static void Impact(Vector3 pos, Vector3 normal)
        {
            if (_impactMat == null)
            {
                _impactMat = MatLib.Solid(new Color(0.05f, 0.05f, 0.05f), 0.1f);
                var g = new MeshGen();
                g.Box(Vector3.zero, new Vector3(0.05f, 0.05f, 0.004f));
                _impactMesh = g.Build("inslag");
            }
            var go = new GameObject("inslag");
            go.AddComponent<MeshFilter>().sharedMesh = _impactMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _impactMat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.transform.position = pos + normal * 0.003f;
            go.transform.rotation = Quaternion.LookRotation(-normal) * Quaternion.Euler(0, 0, Random.Range(0, 90f));
            Object.Destroy(go, 8f);
        }
    }
}

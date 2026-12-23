using System.Collections.Generic;
using UnityEngine;

namespace FF
{
    /// <summary>
    /// Een andere speler (of bot) zoals jij hem ziet. Snapshots van de server
    /// komen 20x per seconde binnen; we tonen ze 0,1 s vertraagd en vloeiend
    /// tussen twee snapshots in (interpolatie), net als in de Godot-versie.
    /// </summary>
    public class Avatar : MonoBehaviour
    {
        public const float InterpDelay = 0.1f;

        public ulong Id;
        public int Team;
        public string Name;
        public CharacterRig Rig { get; private set; }
        public bool Alive { get; private set; }
        public int Hp { get; private set; }
        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public Vector3 EyePosition => _body.Eye(transform.position);

        struct Snap { public float T; public Vector3 Pos; public BodyPose Body; public float Pitch; public int Flags; public int Hp; public int Power; }
        readonly List<Snap> _buf = new List<Snap>();
        BodyPose _body;
        PowerAura _aura;
        public Vector3? Muzzle => _flash != null ? _flash.transform.position : (Vector3?)null;
        string _character, _weapon;
        GameObject _flash;
        float _flashUntil;

        public static Avatar Create(ulong id, string name, int team, string character, string weapon)
        {
            var go = new GameObject("Speler_" + name);
            var a = go.AddComponent<Avatar>();
            a.Id = id; a.Name = name; a.Team = team;
            a._character = character; a._weapon = weapon;
            a.Rig = CharacterRig.Create(go.transform, CharacterData.Decode(character), weapon);
            a.FindFlash();
            return a;
        }

        void FindFlash()
        {
            _flash = null;
            foreach (var t in Rig.GetComponentsInChildren<Transform>())
                if (t.name == "Monding") { _flash = WeaponModels.MuzzleFlash(t); break; }
        }

        public void UpdateInfo(string name, int team, string character, string weapon)
        {
            Name = name; Team = team;
            if (character != _character)
            {
                _character = character; _weapon = weapon;
                Rig.Rebuild(CharacterData.Decode(character), weapon);
                FindFlash();
            }
            else if (weapon != _weapon)
            {
                _weapon = weapon;
                Rig.SetWeapon(weapon);
                FindFlash();
            }
        }

        public void Push(float serverTime, Vector3 pos, BodyPose body, float pitch, int flags, int hp, int power)
        {
            if (_buf.Count > 0 && serverTime <= _buf[_buf.Count - 1].T) return;
            bool wasAlive = _buf.Count > 0 && (_buf[_buf.Count - 1].Flags & 1) != 0;
            bool alive = (flags & 1) != 0;
            // Respawn: niet vanaf de oude plek laten "glijden"
            if (alive && !wasAlive) _buf.Clear();
            _buf.Add(new Snap { T = serverTime, Pos = pos, Body = body, Pitch = pitch, Flags = flags, Hp = hp, Power = power });
            if (_buf.Count > 30) _buf.RemoveAt(0);
            Hp = hp;
        }

        /// <summary>renderTime = geschatte servertijd min de vertraging.</summary>
        public void Tick(float renderTime)
        {
            if (_buf.Count == 0) return;
            Snap a = _buf[0], b = _buf[0];
            if (renderTime <= _buf[0].T) a = b = _buf[0];
            else if (renderTime >= _buf[_buf.Count - 1].T) a = b = _buf[_buf.Count - 1];
            else
            {
                for (int i = 1; i < _buf.Count; i++)
                    if (_buf[i].T >= renderTime) { a = _buf[i - 1]; b = _buf[i]; break; }
            }
            float f = b.T > a.T ? Mathf.InverseLerp(a.T, b.T, renderTime) : 1f;
            transform.position = Vector3.Lerp(a.Pos, b.Pos, f);
            _body = BodyPose.Lerp(a.Body, b.Body, f);
            Yaw = _body.Yaw;
            Pitch = Mathf.Lerp(a.Pitch, b.Pitch, f);
            transform.rotation = Quaternion.Euler(0, Yaw, 0);
            int flags = b.Flags;
            bool alive = (flags & 1) != 0;
            if (alive && !Alive) Rig.ResetDeath();
            Alive = alive;
            Rig.Alive = Alive;
            Rig.Low = _body.Low; Rig.Lean = _body.Lean;
            Rig.Aiming = (flags & 2) != 0;
            Rig.Pitch = Pitch;
            // Lang dood: verbergen
            bool longDead = !alive && _buf.Count > 0 && renderTime - LastAliveTime() > 4f;
            bool ghost = alive && (b.Power & (1 << (int)Power.Ghost)) != 0;
            Rig.gameObject.SetActive(!longDead && !ghost);
            if (_aura == null && b.Power != 0) _aura = gameObject.AddComponent<PowerAura>();
            if (_aura != null) _aura.Set(alive ? b.Power : 0, true);
            if (_flash != null && Time.time > _flashUntil) _flash.SetActive(false);
        }

        float LastAliveTime()
        {
            for (int i = _buf.Count - 1; i >= 0; i--) if ((_buf[i].Flags & 1) != 0) return _buf[i].T;
            return -100f;
        }

        public void ShowPellets(Vector3 origin, Vector3[] ends)
        {
            Vector3 muzzle = _flash != null ? _flash.transform.position : origin;
            if (_flash != null) { _flash.SetActive(true); _flashUntil = Time.time + 0.06f; }
            Sfx.Play(Sfx.Shot("shotgun"), muzzle, 1f);
            foreach (var e in ends) Fx.Tracer(muzzle, e);
        }

        public void ShowRocketFlash()
        {
            if (_flash != null) { _flash.SetActive(true); _flashUntil = Time.time + 0.06f; }
        }

        public void ShowShot(Vector3 origin, Vector3 end, string weapon, bool hitPlayer)
        {
            Vector3 muzzle = _flash != null ? _flash.transform.position : origin;
            if (_flash != null) { _flash.SetActive(true); _flashUntil = Time.time + 0.05f; }
            Fx.Tracer(muzzle, end);
            Sfx.Play(Sfx.Shot(weapon), muzzle, 1f);
            if (!hitPlayer && Physics.Raycast(origin, (end - origin).normalized, out var hit, (end - origin).magnitude + 0.1f, ~((1 << 2) | (1 << MapKit.LayerTier2))))
                Fx.Impact(hit.point, hit.normal);
        }
    }
}

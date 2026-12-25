using System.IO;
using System.Text;
using UnityEngine;

namespace FF
{
    /// <summary>Berichttypes. Client -> server onder 50, server -> client vanaf 50.</summary>
    public static class Msg
    {
        public const int ProtocolVersion = 4;      // 2: spelmodus Overdrive, 3: liggen en leunen, 4: modi met doelen
        public const ushort DefaultPort = 8832;
        public const int MaxPerTeam = 12;           // 12 vs 12
        public const int MaxClients = 32;           // 24 spelers + spectators (GOK)
        public const float SnapshotRate = 20f;      // snapshots per seconde (zelfde als Godot-versie)
        public const float StateRate = 30f;         // client stuurt eigen positie 30x per seconde

        // client -> server
        public const byte CState = 1, CTeam = 2, CLoadout = 3, CFire = 4, CReload = 5, CTeamName = 6, CAdmin = 7, CWeapon = 8;
        // server -> client
        public const byte SWelcome = 50, SRoster = 51, SSnap = 52, SSpawn = 53, SShot = 54, SHitMark = 55,
            SKill = 56, SAmmo = 57, SRound = 58, SText = 59, STeamReply = 60, SAdminReply = 61, SHurt = 62;
        // alleen Overdrive
        public const byte SItems = 70, SItem = 71, SItemGone = 72, SArena = 73, SPellets = 74, SRocket = 75, SBoom = 76,
            SPush = 77, SAnnounce = 78, SPickup = 79;
        // teammodi met een doel
        public const byte SGoals = 80, SGoalNews = 81;

        // teams
        public const int TeamNone = -2;      // nog niet gekozen
        public const int TeamSpectator = -1;
        public const int TeamAuto = -3;      // alleen in verzoek: "kies maar"
    }

    /// <summary>Simpele schrijver voor berichten (los van Netcode, zodat alleen Net.cs Netcode kent).</summary>
    public class PacketWriter
    {
        readonly MemoryStream _ms = new MemoryStream(256);
        readonly BinaryWriter _w;
        public byte Type { get; }

        public PacketWriter(byte type)
        {
            Type = type;
            _w = new BinaryWriter(_ms, Encoding.UTF8);
            _w.Write(type);
        }

        public PacketWriter B(bool v) { _w.Write(v); return this; }
        public PacketWriter U8(int v) { _w.Write((byte)Mathf.Clamp(v, 0, 255)); return this; }
        public PacketWriter S8(int v) { _w.Write((sbyte)Mathf.Clamp(v, -128, 127)); return this; }
        public PacketWriter I(int v) { _w.Write(v); return this; }
        public PacketWriter U64(ulong v) { _w.Write(v); return this; }
        public PacketWriter F(float v) { _w.Write(v); return this; }
        public PacketWriter Str(string v) { _w.Write(v ?? ""); return this; }
        public PacketWriter V3(Vector3 v) { _w.Write(v.x); _w.Write(v.y); _w.Write(v.z); return this; }
        /// <summary>Houding in 2 bytes. De kijkrichting (Yaw) gaat apart mee.</summary>
        public PacketWriter Body(BodyPose p) => U8(Mathf.RoundToInt(p.Low * 100f)).S8(Mathf.RoundToInt(p.Lean * 100f));
        /// <summary>Hoek in graden als 16 bits.</summary>
        public PacketWriter Angle(float deg)
        {
            _w.Write((short)Mathf.RoundToInt(Mathf.DeltaAngle(0, deg) * 100f));
            return this;
        }

        public byte[] ToArray() { _w.Flush(); return _ms.ToArray(); }
    }

    public class PacketReader
    {
        readonly BinaryReader _r;
        public byte Type { get; }

        public PacketReader(byte[] data)
        {
            _r = new BinaryReader(new MemoryStream(data), Encoding.UTF8);
            Type = _r.ReadByte();
        }

        public bool B() => _r.ReadBoolean();
        public int U8() => _r.ReadByte();
        public int S8() => _r.ReadSByte();
        public int I() => _r.ReadInt32();
        public ulong U64() => _r.ReadUInt64();
        public float F() => _r.ReadSingle();
        public string Str() => _r.ReadString();
        public Vector3 V3() => new Vector3(_r.ReadSingle(), _r.ReadSingle(), _r.ReadSingle());
        public BodyPose Body(float yaw)
        {
            float low = Mathf.Clamp(U8() / 100f, 0f, BodyPose.Prone);
            return new BodyPose(low, Mathf.Clamp(S8() / 100f, -1f, 1f), yaw);
        }
        public float Angle() => _r.ReadInt16() / 100f;
    }
}

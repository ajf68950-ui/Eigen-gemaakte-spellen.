using UnityEngine;
using UnityEngine.InputSystem;

namespace FF
{
    /// <summary>
    /// Alle besturing op één plek: toetsenbord + muis en Xbox/PlayStation-controller
    /// (Unity Input System herkent beide). Spelcode leest alleen dit, nooit
    /// direct apparaten.
    ///
    /// Toetsenbord/muis: WASD lopen, muis kijken, links schieten, rechts richten,
    /// spatie springen, Ctrl/C vasthouden hurken, Z liggen, Q/E om een hoek leunen, Shift sprinten, R herladen, V 1e/3e persoon,
    /// Tab scorebord, M kaart, B team/wapen, Esc menu.
    /// Controller: linkerstick lopen, rechterstick kijken, RT schieten, LT richten,
    /// A/kruis springen, B/rondje tikken hurken en vasthouden liggen, LB/RB leunen, X/vierkant herladen, L3 sprinten,
    /// Y/driehoek of d-pad omhoog 1e/3e persoon, d-pad omlaag kaart, View/Share scorebord,
    /// Menu/Options pauze, LB/RB andere speler volgen (spectator).
    /// Overdrive: 1-6, muiswiel of Q/E wisselt van wapen, op de controller LB/RB. Springknop
    /// vasthouden = blijven springen.
    /// </summary>
    public static class GameInput
    {
        /// <summary>Als een menu open is, gaat besturing naar de UI.</summary>
        public static bool Blocked;

        static Keyboard K => Keyboard.current;
        static Mouse M => Mouse.current;
        static Gamepad G => Gamepad.current;

        public static bool UsingGamepad { get; private set; }

        const float PadHoldTime = 0.3f;
        static float _padCrouchT = -1f;
        static bool _padCrouchTap, _padProne;

        public static void Update()
        {
            if (G != null && (G.leftStick.ReadValue().sqrMagnitude > 0.1f || G.rightStick.ReadValue().sqrMagnitude > 0.1f ||
                              G.buttonSouth.wasPressedThisFrame || G.rightTrigger.ReadValue() > 0.3f)) UsingGamepad = true;
            if (M != null && M.delta.ReadValue().sqrMagnitude > 4f) UsingGamepad = false;
            if (K != null && K.anyKey.wasPressedThisFrame) UsingGamepad = false;

            // B/rondje: kort = hurken, even vasthouden = liggen
            _padCrouchTap = _padProne = false;
            if (G == null || Blocked) { _padCrouchT = -1f; return; }
            if (G.buttonEast.wasPressedThisFrame) _padCrouchT = 0f;
            else if (_padCrouchT >= 0f)
            {
                _padCrouchT += Time.unscaledDeltaTime;
                if (!G.buttonEast.isPressed) { _padCrouchTap = true; _padCrouchT = -1f; }
                else if (_padCrouchT > PadHoldTime) { _padProne = true; _padCrouchT = -1f; }
            }
        }

        public static Vector2 Move
        {
            get
            {
                if (Blocked) return Vector2.zero;
                Vector2 v = Vector2.zero;
                if (K != null)
                {
                    if (K.wKey.isPressed || K.upArrowKey.isPressed) v.y += 1;
                    if (K.sKey.isPressed || K.downArrowKey.isPressed) v.y -= 1;
                    if (K.dKey.isPressed || K.rightArrowKey.isPressed) v.x += 1;
                    if (K.aKey.isPressed || K.leftArrowKey.isPressed) v.x -= 1;
                }
                if (G != null)
                {
                    var s = G.leftStick.ReadValue();
                    if (s.magnitude > 0.15f) v += s;
                }
                return Vector2.ClampMagnitude(v, 1f);
            }
        }

        /// <summary>Kijkbeweging in graden voor deze frame.</summary>
        public static Vector2 Look(float dt, float zoomFactor)
        {
            if (Blocked) return Vector2.zero;
            Vector2 v = Vector2.zero;
            if (M != null) v += M.delta.ReadValue() * 0.08f * Settings.MouseSensitivity * zoomFactor;
            if (G != null)
            {
                var s = G.rightStick.ReadValue();
                if (s.magnitude > 0.12f)
                {
                    // Zachte curve: fijn richten, snel draaien bij volle uitslag
                    s = s.normalized * Mathf.Pow((s.magnitude - 0.12f) / 0.88f, 1.6f);
                    v += new Vector2(s.x * 220f, s.y * 160f) * dt * Settings.PadSensitivity * zoomFactor;
                }
            }
            if (Settings.InvertY) v.y = -v.y;
            return v;
        }

        public static bool FireHeld => !Blocked && ((M != null && M.leftButton.isPressed) || (G != null && G.rightTrigger.ReadValue() > 0.4f));
        public static bool AimHeld => !Blocked && ((M != null && M.rightButton.isPressed) || (G != null && G.leftTrigger.ReadValue() > 0.4f));
        public static bool JumpPressed => !Blocked && ((K != null && K.spaceKey.wasPressedThisFrame) || (G != null && G.buttonSouth.wasPressedThisFrame));
        public static bool JumpHeld => !Blocked && ((K != null && K.spaceKey.isPressed) || (G != null && G.buttonSouth.isPressed));

        /// <summary>Overdrive: 1 t/m 6 = direct een wapen, anders 0.</summary>
        public static int WeaponSlot
        {
            get
            {
                if (Blocked || K == null) return 0;
                for (int i = 0; i < 6; i++) if (K[Key.Digit1 + i].wasPressedThisFrame || K[Key.Numpad1 + i].wasPressedThisFrame) return i + 1;
                return 0;
            }
        }

        /// <summary>Overdrive: volgend (+1) of vorig (-1) wapen. Muiswiel, Q/E, LB/RB of d-pad links/rechts.</summary>
        public static int WeaponCycle
        {
            get
            {
                if (Blocked) return 0;
                if (M != null)
                {
                    float w = M.scroll.ReadValue().y;
                    if (w > 0.01f) return -1;
                    if (w < -0.01f) return 1;
                }
                if (K != null) { if (K.eKey.wasPressedThisFrame) return 1; if (K.qKey.wasPressedThisFrame) return -1; }
                if (G != null)
                {
                    if (G.rightShoulder.wasPressedThisFrame || G.dpad.right.wasPressedThisFrame || G.buttonWest.wasPressedThisFrame) return 1;
                    if (G.leftShoulder.wasPressedThisFrame || G.dpad.left.wasPressedThisFrame) return -1;
                }
                return 0;
            }
        }

        public static bool CrouchHeld => !Blocked && ((K != null && (K.leftCtrlKey.isPressed || K.cKey.isPressed)) || (G != null && G.buttonEast.isPressed));
        /// <summary>Alleen het toetsenbord: hurken zolang je de toets vasthoudt.</summary>
        public static bool CrouchKeyHeld => !Blocked && K != null && (K.leftCtrlKey.isPressed || K.cKey.isPressed);
        /// <summary>Alleen de controller: tik = hurken aan of uit.</summary>
        public static bool CrouchTapped => !Blocked && _padCrouchTap;
        /// <summary>Liggen aan of uit.</summary>
        public static bool PronePressed => !Blocked && (_padProne || (K != null && K.zKey.wasPressedThisFrame));
        /// <summary>Om een hoek kijken: -1 links, +1 rechts.</summary>
        public static float Lean => Blocked ? 0f :
            ((K != null && K.eKey.isPressed) || (G != null && G.rightShoulder.isPressed) ? 1f : 0f) -
            ((K != null && K.qKey.isPressed) || (G != null && G.leftShoulder.isPressed) ? 1f : 0f);
        public static bool SprintHeld => !Blocked && ((K != null && K.leftShiftKey.isPressed) || (G != null && G.leftStickButton.isPressed));
        public static bool ReloadPressed => !Blocked && ((K != null && K.rKey.wasPressedThisFrame) || (G != null && G.buttonWest.wasPressedThisFrame));
        public static bool SwitchCameraPressed => !Blocked && ((K != null && K.vKey.wasPressedThisFrame) || (G != null && (G.buttonNorth.wasPressedThisFrame || G.dpad.up.wasPressedThisFrame)));
        public static bool ScoreboardHeld => (K != null && K.tabKey.isPressed) || (G != null && G.selectButton.isPressed);
        public static bool TeamMenuPressed => (K != null && K.bKey.wasPressedThisFrame);
        public static bool MapPressed => (K != null && K.mKey.wasPressedThisFrame) || (G != null && G.dpad.down.wasPressedThisFrame);
        public static bool PausePressed => (K != null && K.escapeKey.wasPressedThisFrame) || (G != null && G.startButton.wasPressedThisFrame);
        public static bool NextTargetPressed => !Blocked && ((M != null && M.leftButton.wasPressedThisFrame) || (G != null && G.rightShoulder.wasPressedThisFrame));
        public static bool PrevTargetPressed => !Blocked && ((M != null && M.rightButton.wasPressedThisFrame) || (G != null && G.leftShoulder.wasPressedThisFrame));
        public static bool FreeCamPressed => !Blocked && ((K != null && K.spaceKey.wasPressedThisFrame) || (G != null && G.buttonSouth.wasPressedThisFrame));
        public static float UpDown => Blocked ? 0 : ((K != null && K.eKey.isPressed) || (G != null && G.rightShoulder.isPressed) ? 1 : 0) -
                                                  ((K != null && K.qKey.isPressed) || (G != null && G.leftShoulder.isPressed) ? 1 : 0);
        public static bool AdminPressed => K != null && K.f2Key.wasPressedThisFrame;
        public static bool FpsTogglePressed => K != null && K.f3Key.wasPressedThisFrame;

        public static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}

using UnityEngine;
using UnityEngine.InputSystem;

namespace Flowstate.Skating
{
    public sealed class SkateLabStations : MonoBehaviour
    {
        public FPSController player;
        public Transform[] stations;
        [SerializeField] SkateProfile[] motionProfiles;
        SkateLocomotion locomotion;
        GUIStyle profileLabel;
        int selected;

        public SkateProfile PendingProfile { get; private set; }

        void OnEnable()
        {
            if (player) player.TryGetComponent(out locomotion);
        }

        void Update()
        {
            if (locomotion && PendingProfile && !locomotion.IsActive)
            {
                locomotion.Configure(PendingProfile);
                PendingProfile = null;
            }
            if (Keyboard.current?.f7Key.wasPressedThisFrame == true || Input.GetKeyDown(KeyCode.F7))
                SelectNextProfile();

            if (!player || stations == null || stations.Length == 0) return;
            for (int i = 0; i < Mathf.Min(stations.Length, 9); i++)
            {
                if (!Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1 + i))) continue;
                selected = i;
                player.TryTeleportToGround(stations[i]);
                return;
            }
            if (Input.GetKeyDown(KeyCode.F6) || player.transform.position.y < -12f)
                player.TryTeleportToGround(stations[selected]);
        }

        public bool SelectNextProfile()
        {
            if (!locomotion || motionProfiles == null || motionProfiles.Length < 2) return false;

            int current = System.Array.IndexOf(motionProfiles, PendingProfile ? PendingProfile : locomotion.Profile);
            SkateProfile next = motionProfiles[(current + 1) % motionProfiles.Length];
            if (!next) return false;
            if (locomotion.IsActive) PendingProfile = next == locomotion.Profile ? null : next;
            else locomotion.Configure(next);
            return true;
        }

        void OnGUI()
        {
            if (!locomotion || !locomotion.Profile || motionProfiles == null || motionProfiles.Length < 2) return;
            if (profileLabel == null)
                profileLabel = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontSize = 14, wordWrap = true };

            float width = Mathf.Min(340f, Screen.width * 0.52f);
            GUILayout.BeginArea(new Rect(Screen.width - width - 16f, 16f, width, 96f), GUI.skin.box);
            GUILayout.Label($"Perfil activo  ·  {locomotion.Profile.name}", profileLabel);
            GUILayout.Label(PendingProfile
                ? $"Siguiente  ·  {PendingProfile.name}\nBaja de la tabla con K para activarlo."
                : "F7  ·  Cambiar perfil", profileLabel);
            GUILayout.EndArea();
        }
    }
}

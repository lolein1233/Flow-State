using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Flowstate.Skating
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(800)]
    public sealed class SkateDiagnostics : MonoBehaviour
    {
        [SerializeField] bool show;
        readonly SkateTelemetryFrame[] history = new SkateTelemetryFrame[18000];
        SkateLocomotion locomotion;
        int count, next;
        long lastTick;
        float intervalStart, sampledHz;
        int sampledTicks;
        string notification;
        GUIStyle text;
        int diagnosticView;
        Camera labCamera;
        SkatePresentation presentation;

        void OnEnable()
        {
            locomotion = GetComponent<SkateLocomotion>();
            presentation = GetComponent<SkatePresentation>();
            labCamera = GetComponentInChildren<Camera>(true);
            if (locomotion) locomotion.StepCompleted += Capture;
        }

        void OnDisable()
        {
            if (locomotion) locomotion.StepCompleted -= Capture;
        }

        void Capture(SkateTelemetryFrame frame)
        {
            if (frame.Ticks <= lastTick)
            {
                count = next = sampledTicks = 0;
                intervalStart = Time.unscaledTime;
            }
            lastTick = frame.Ticks;
            history[next] = frame;
            next = (next + 1) % history.Length;
            count = Mathf.Min(count + 1, history.Length);
            sampledTicks++;
            float elapsed = Time.unscaledTime - intervalStart;
            if (elapsed >= 1f)
            {
                sampledHz = sampledTicks / elapsed;
                sampledTicks = 0;
                intervalStart = Time.unscaledTime;
            }
        }

        void Update()
        {
            if (Input.GetKeyDown(KeyCode.F3)) show = !show;
            if (Input.GetKeyDown(KeyCode.F9)) diagnosticView = (diagnosticView + 1) % 4;
            if (Input.GetKeyDown(KeyCode.F8) && count > 0)
            {
                try { notification = Export(); }
                catch (IOException error) { notification = error.Message; }
                catch (UnauthorizedAccessException error) { notification = error.Message; }
            }
        }

        void LateUpdate()
        {
            if (diagnosticView == 0 || !labCamera || !locomotion || !locomotion.IsActive ||
                (presentation && presentation.UseFirstPerson) || Time.timeScale == 0f) return;
            var frame = locomotion.Frame;
            Vector3 focus = frame.FootPosition + locomotion.ViewOffset + Vector3.up * (diagnosticView == 3 ? 0.27f : 1.0f);
            Vector3 right = Vector3.Cross(Vector3.up, frame.Forward).normalized;
            Vector3 offset = diagnosticView == 2 ? frame.Forward * 4.5f : right * (diagnosticView == 3 ? 2f : 4.5f);
            offset += Vector3.up * (diagnosticView == 3 ? 0.47f : 0.15f);
            labCamera.transform.SetPositionAndRotation(focus + offset, Quaternion.LookRotation(-offset, Vector3.up));
        }

        void OnGUI()
        {
            if (!show || !locomotion) return;
            if (text == null) text = new GUIStyle(GUI.skin.label) { fontSize = 14, wordWrap = true };
            SkateTelemetryFrame frame = locomotion.Frame;
            Vector3 velocity = frame.Velocity, normal = frame.GroundNormal;
            float slope = Vector3.Angle(Vector3.up, normal);
            GUILayout.BeginArea(new Rect(18, 18, 430, 390), GUI.skin.box);
            bool shopify = locomotion.Profile && locomotion.Profile.useBoardTuning && locomotion.Profile.boardBehaviour == BoardBehaviour.Shopify;
            GUILayout.Label(shopify
                ? "K Montar / bajar   W Empujar   S Frenar\nA / D Girar en suelo y aire   Shift Derrapar\nMantén Espacio para cargar y suelta para saltar\nEspacio otra vez: truco aéreo\nT / Y Equilibrio   V Cámara   Ctrl Soltar"
                : "K Montar / bajar   W Avanzar   E Boost\nA / D Girar   S Frenar   Shift Derrapar\nEspacio Ollie   Espacio otra vez: truco aéreo\nA + Espacio Varial   D + Espacio Impossible\nT / Y Equilibrio   V Cámara   Ctrl Soltar", text);
            GUILayout.Label($"{(locomotion.IsActive ? frame.State.ToString() : "A pie")}  ·  {sampledHz:F0} pasos/s");
            if (locomotion.Profile) GUILayout.Label(locomotion.Profile.name);
            GUILayout.Label($"Rapidez  {frame.SourceSpeed:F3} U/paso   Objetivo  {frame.TargetSourceSpeed:F3}");
            GUILayout.Label($"Velocidad  {velocity.magnitude:F2} U Unity/s   Δv  {frame.Acceleration:F2} U Unity/s²");
            GUILayout.Label($"Dirección  {frame.Forward.x:F2}, {frame.Forward.z:F2}   Giro  {frame.YawRate:F0} °/s");
            GUILayout.Label($"Apoyo  {(frame.Supported ? "sí" : "no")}   Normal  {normal.x:F2}, {normal.y:F2}, {normal.z:F2}   {slope:F0}°");
            GUILayout.Label($"Aire  {frame.AirTime:F2} s   Avance  {frame.Distance:F2} U Unity   Cadena  {frame.Chain}");
            GUILayout.Label("1–6 Estaciones   F6 Reiniciar   F7 Cambiar perfil\nF3 Telemetría   F8 CSV   F9 Lateral / frente / pies");
            if (!string.IsNullOrEmpty(notification)) GUILayout.Label(notification, text);
            GUILayout.EndArea();
        }

        public string Export()
        {
            string folder = Path.Combine(Application.persistentDataPath, "SkatingTelemetry");
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, "skating-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmssfff", CultureInfo.InvariantCulture) + ".csv");
            using var writer = new StreamWriter(path);
            writer.WriteLine("step,time_s,state,speed_source,target_source,scale,velocity_x,velocity_y,velocity_z,accel,yaw_deg_s,grounded,normal_x,normal_y,normal_z,distance,air_s,chain,tick_rate,air_trick,balance_trick");
            int start = (next - count + history.Length) % history.Length;
            for (int i = 0; i < count; i++)
            {
                SkateTelemetryFrame f = history[(start + i) % history.Length];
                writer.WriteLine(FormattableString.Invariant(
                    $"{f.Ticks},{(double)f.Ticks / Mathf.Max(1, f.TickRate):R},{f.State},{f.SourceSpeed:R},{f.TargetSourceSpeed:R},{f.UnityUnitsPerSourceUnit:R},{f.Velocity.x:R},{f.Velocity.y:R},{f.Velocity.z:R},{f.Acceleration:R},{f.YawRate:R},{f.Supported},{f.GroundNormal.x:R},{f.GroundNormal.y:R},{f.GroundNormal.z:R},{f.Distance:R},{f.AirTime:R},{f.Chain},{f.TickRate},{f.AirTrick},{f.BalanceTrick}"));
            }
            Debug.Log("Skating telemetry saved to " + path);
            return path;
        }
    }
}

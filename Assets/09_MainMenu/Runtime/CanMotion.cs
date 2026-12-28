using UnityEngine;

namespace FlowState.Menu
{
    public sealed class CanMotion : MonoBehaviour
    {
        public Transform can;
        public Transform nozzle;
        public AnimationCurve turnCurve = new AnimationCurve(new Keyframe(0,0),new Keyframe(.12f,-.08f),new Keyframe(.62f,1.08f),new Keyframe(.82f,.975f),new Keyframe(1,1));
        [Range(0,1)] public float motionScale=1;
        [Header("Foreground depth")]
        public FlowStateMenuCameraController cameraController;
        [Tooltip("Extra travel against the camera, in local units: the can is the closest layer.")]
        public Vector2 parallax=new Vector2(.3f,.14f);
        [Header("Painting pass")]
        [Tooltip("Where the nozzle floats while it writes on the wall, seen from the stroke.")]
        public Vector3 standOff=new Vector3(.12f,.02f,-1.1f);
        [Min(.1f)] public float flySeconds=.5f, returnSeconds=.75f;
        [System.NonSerialized] public GraffitiMenuPainter painter;
        // 0 resting in the foreground, 1 writing on the wall.
        float flight, below;
        bool flying;
        Vector3 aim, aimSpeed;
        // With reduced motion the can stays in its place and the word still paints.
        bool Travels=>painter&&motionScale>.5f;
        public bool AtWall=>!Travels||flying&&flight>=1;
        Vector3 origin, nozzleOrigin;
        Quaternion rest;
        float yaw, from, target, elapsed, duration, sprayKick;
        bool turning;
        public event System.Action<int,float> RotationStarted;
        public event System.Action RotationCompleted;
        public float Progress => turning?Mathf.Clamp01(elapsed/duration):1;
        public bool IsTurning => turning;
        void Awake() { origin=can.localPosition; rest=can.localRotation; if(nozzle) nozzleOrigin=nozzle.localPosition; }
        public void Turn(int direction,float seconds)
        {
            from=yaw; target=yaw+90*direction; elapsed=0; duration=Mathf.Max(.15f,seconds); turning=true;
            RotationStarted?.Invoke(direction,duration);
        }
        public void Spray() { sprayKick=1; }
        // First appearance: it comes up from under the frame, straight to the wall.
        public void Enter() { below=1; aim=painter.SprayTarget; FlyToWall(); }
        public void FlyToWall() { flying=true; }
        public void Return() { flying=false; }
        void Update()
        {
            float dt=Time.unscaledDeltaTime;
            if(turning)
            {
                elapsed+=dt;
                yaw=Mathf.LerpUnclamped(from,target,turnCurve.Evaluate(Progress));
                if(elapsed>=duration) { yaw=target%360; turning=false; RotationCompleted?.Invoke(); }
            }
            sprayKick=Mathf.MoveTowards(sprayKick,0,dt*5);
            float t=Time.unscaledTime;
            // A long first frame must not swallow the entrance.
            float step=Mathf.Min(dt,.05f);
            flight=Travels?Mathf.MoveTowards(flight,flying?1:0,step/(flying?flySeconds:returnSeconds)):0;
            below=Mathf.MoveTowards(below,0,step/flySeconds);
            float reach=Mathf.SmoothStep(0,1,flight);
            float impulse=turning?Mathf.Sin(Progress*Mathf.PI):0;
            Vector2 look=cameraController?cameraController.Response:Vector2.zero;
            can.localRotation=Quaternion.Euler(look.y*2.5f*motionScale,0,look.x*3.5f*motionScale)*rest*Quaternion.Euler(Mathf.Sin(t*1.1f)*.65f*motionScale+sprayKick*3, Mathf.LerpAngle(yaw,0,reach), (Mathf.Sin(t*.75f)*1.1f+impulse*4)*motionScale);
            can.localPosition=origin+new Vector3(Mathf.Sin(t*.62f)*.045f-look.x*parallax.x,Mathf.Sin(t*1.3f)*.05f+impulse*.09f-look.y*parallax.y,-sprayKick*.06f)*motionScale;
            if(Travels&&(flight>0||below>0))
            {
                // Under the words on both trips, so it never hides what it just wrote.
                // The hand: the can leans into the wall and drags behind the stroke it is writing.
                aim=Vector3.SmoothDamp(aim,painter.SprayTarget,ref aimSpeed,painter.IsPainting?.035f:.16f,Mathf.Infinity,Mathf.Max(dt,.0001f));
                can.rotation=Quaternion.Euler(16*reach,0,(-9-Mathf.Clamp(aimSpeed.x,-3,3)*4)*reach)*can.rotation;
                Vector3 home=can.position+Vector3.down*(below*4), wall=can.position+aim+standOff-nozzle.position;
                can.position=Vector3.Lerp(home,wall,reach)+Vector3.down*(Mathf.Sin(reach*Mathf.PI)*1.3f);
            }
            if(nozzle) nozzle.localPosition=nozzleOrigin+Vector3.down*(sprayKick*.025f);
        }
    }
}

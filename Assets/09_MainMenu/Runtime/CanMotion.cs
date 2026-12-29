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
        public Vector2 parallax=new Vector2(.75f,.34f);
        [Tooltip("Degrees the can shows of its top (x), side (y) and lean (z) at full camera travel.")]
        public Vector3 lookAngles=new Vector3(6,20,6);
        [Header("Entrance")]
        [Tooltip("Rises from under the frame while the logo paints itself.")]
        [Min(.1f)] public float enterSeconds=1.1f;
        [Header("Painting pass")]
        [Tooltip("Where the nozzle floats while it writes on the wall, seen from the stroke.")]
        public Vector3 standOff=new Vector3(.5f,-.05f,-1);
        [Tooltip("It shrinks on its way to the wall, so it does not hide the word it is writing.")]
        [Range(.3f,1)] public float wallScale=.6f;
        [Min(.1f)] public float flySeconds=.55f, returnSeconds=.7f;
        [Tooltip("Both trips: it winds up before leaving and swings past before settling.")]
        public AnimationCurve flyCurve=new AnimationCurve(new Keyframe(0,0),new Keyframe(.2f,-.07f),new Keyframe(.85f,1.04f),new Keyframe(1,1));
        [System.NonSerialized] public GraffitiMenuPainter painter;
        // 0 resting in the foreground, 1 writing on the wall.
        float flight, arc, wallYaw;
        bool flying;
        Vector3 aim, aimSpeed, restScale;
        public bool CanPaint=>flight>=1;
        // 0 under the frame, 1 in its place. It starts lower: the notice before the menu is still fading out.
        float arrival=-.25f;
        // The can hangs a little behind the camera and swings past it before settling.
        Vector2 sway, swaySpeed;
        Vector3 origin, nozzleOrigin;
        Quaternion rest;
        float yaw, from, target, elapsed, duration, sprayKick, side=1;
        bool turning;
        public event System.Action<int,float> RotationStarted;
        public event System.Action RotationCompleted;
        public float Progress => turning?Mathf.Clamp01(elapsed/duration):1;
        public bool IsTurning => turning;
        public bool HasEntered {get;private set;}
        void Awake() { origin=can.localPosition; rest=can.localRotation; restScale=can.localScale; if(nozzle) nozzleOrigin=nozzle.localPosition; }
        public void Turn(int direction,float seconds)
        {
            from=yaw; target=yaw+90*direction; elapsed=0; duration=Mathf.Max(.15f,seconds); turning=true; side=direction;
            RotationStarted?.Invoke(direction,duration);
        }
        public void Spray() { sprayKick=1; }
        public void Enter() { HasEntered=true; FlyToWall(); }
        public void FlyToWall() { flying=true; }
        public void Return() { flying=false; }
        void Update()
        {
            float dt=Time.unscaledDeltaTime;
            // A long frame must not swallow the entrance nor blow up the spring.
            float step=Mathf.Min(dt,.05f);
            if(turning)
            {
                elapsed+=dt;
                yaw=Mathf.LerpUnclamped(from,target,turnCurve.Evaluate(Progress));
                if(elapsed>=duration) { yaw=target; turning=false; RotationCompleted?.Invoke(); }
            }
            // The cap stays pressed for as long as the word is being painted.
            sprayKick=Mathf.MoveTowards(sprayKick,painter&&painter.IsPainting?1:0,dt*5);
            if(HasEntered) arrival=Mathf.MoveTowards(arrival,1,step/enterSeconds);
            float p=Mathf.Max(0,arrival)-1, bounce=1.5f*motionScale, below=-p*p*((bounce+1)*p+bounce);
            Vector2 look=cameraController?cameraController.Response:Vector2.zero;
            swaySpeed+=((look-sway)*55-swaySpeed*8)*step;
            sway+=swaySpeed*step;
            // The rise and the first flight are a single gesture.
            bool away=flying&&painter&&arrival>=.45f;
            // Chosen only at either end, so changing its mind halfway never makes it jump.
            // Its sign is the side it leans to, its size how high it hops. At the wall the nozzle always faces it.
            if(flight<=0||flight>=1)
            {
                arc=(flight<=0?.8f:-.5f)*motionScale;
                wallYaw=Mathf.Round(((turning?target:yaw)+side*270)/360)*360;
            }
            flight=Mathf.MoveTowards(flight,away?1:0,step/(away?flySeconds:returnSeconds));
            float reach=flyCurve.Evaluate(flight), near=Mathf.Clamp01(reach), air=Mathf.Sin(near*Mathf.PI);
            float t=Time.unscaledTime;
            float impulse=turning?Mathf.Sin(Progress*Mathf.PI):0, shiver=Mathf.Sin(t*70)*sprayKick;
            can.localScale=restScale*Mathf.LerpUnclamped(1,wallScale,reach);
            // On the wall it leans into it with the body hanging to the right, away from the letters already written.
            can.localRotation=Quaternion.Euler(14*near,0,12*near+arc*air*20+Mathf.Clamp(aimSpeed.y,-8,8)*near)
                *Quaternion.Euler(sway.y*lookAngles.x*motionScale,0,(sway.x*lookAngles.z-side*impulse*7+sprayKick*5+shiver*.35f)*motionScale)*rest
                *Quaternion.Euler((Mathf.Sin(t*1.1f)*1.1f+sprayKick*3)*motionScale,Mathf.LerpUnclamped(yaw,wallYaw,reach)+(sway.x*lookAngles.y+Mathf.Sin(t*.5f)*3-below*240)*motionScale,Mathf.Sin(t*.75f)*1.5f*motionScale);
            can.localPosition=origin+Vector3.down*(below*4.6f)
                +new Vector3(Mathf.Sin(t*.62f)*.06f-sway.x*parallax.x,Mathf.Sin(t*1.3f)*.07f+impulse*.26f-sway.y*parallax.y,-sprayKick*.06f)*motionScale;
            if(flight>0)
            {
                // Going back it lets go from the end of the word instead of chasing the next one.
                if(away) aim=Vector3.SmoothDamp(aim,painter.SprayTarget,ref aimSpeed,painter.IsPainting?.05f:.14f,Mathf.Infinity,Mathf.Max(dt,.0001f));
                else aimSpeed=Vector3.MoveTowards(aimSpeed,Vector3.zero,dt*60);
                can.position=Vector3.LerpUnclamped(can.position,can.position+aim+standOff-nozzle.position,reach)+Vector3.up*(Mathf.Abs(arc)*air);
            }
            else if(painter) { aim=painter.SprayTarget; aimSpeed=Vector3.zero; }
            if(nozzle) nozzle.localPosition=nozzleOrigin+Vector3.down*(sprayKick*.025f);
        }
    }
}

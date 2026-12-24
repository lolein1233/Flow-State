using UnityEngine;

// Actor de una película. Camina con su Animator o toma poses dibujadas aquí: cadera, torso, manos y pies.
// Las medidas son metros reales desde el suelo, con el actor mirando hacia +z.
internal sealed class ObraActor
{
    public struct Pose
    {
        public Vector3 hips, turn;
        public float bend, twist, nod;
        public Vector3 left, right, leftFoot, rightFoot;
        // En el aire el pie sigue a la pierna; en el suelo la suela va plana.
        public bool air;

        public static Pose Stand => new() { hips = new(0,1.31f,0), left = new(-.36f,1.3f,.08f), right = new(.36f,1.3f,.08f),
            leftFoot = new(-.17f,.24f,0), rightFoot = new(.17f,.24f,0) };

        public static Pose Lerp(Pose a, Pose b, float t) => Mix(a,b,Mathf.SmoothStep(0,1,t));

        // Sin frenar en los extremos: para encadenar poses.
        public static Pose Mix(Pose a, Pose b, float t) => new() { hips = Vector3.LerpUnclamped(a.hips,b.hips,t), turn = Vector3.LerpUnclamped(a.turn,b.turn,t), bend = Mathf.LerpUnclamped(a.bend,b.bend,t),
            twist = Mathf.LerpUnclamped(a.twist,b.twist,t), nod = Mathf.LerpUnclamped(a.nod,b.nod,t), left = Vector3.LerpUnclamped(a.left,b.left,t), right = Vector3.LerpUnclamped(a.right,b.right,t),
            leftFoot = Vector3.LerpUnclamped(a.leftFoot,b.leftFoot,t), rightFoot = Vector3.LerpUnclamped(a.rightFoot,b.rightFoot,t), air = t < .5f ? a.air : b.air };

        // La misma pose hacia el otro lado.
        public Pose Mirrored()
        {
            static Vector3 Flip(Vector3 v) => new(-v.x,v.y,v.z);
            return new Pose { hips = Flip(hips), turn = new(turn.x,-turn.y,-turn.z), bend = bend, twist = -twist, nod = nod,
                left = Flip(right), right = Flip(left), leftFoot = Flip(rightFoot), rightFoot = Flip(leftFoot), air = air };
        }
    }

    static readonly int Speed = Animator.StringToHash("Speed"), Rate = Animator.StringToHash("LocomotionRate"), Grounded = Animator.StringToHash("Grounded");
    static readonly int Tint = Shader.PropertyToID("_BaseColor");
    public readonly Transform Root;
    public readonly Animator animator;
    readonly Transform[] bones, spine = new Transform[3];
    readonly Quaternion[] rest;
    readonly Transform hips, head;
    internal readonly Transform[] leftArm, rightArm, leftLeg, rightLeg;
    readonly Quaternion hipsRest, leftSole, rightSole;

    public Transform Hips => hips;
    public Transform Back => spine[2];
    public Transform LeftHand => leftArm[2];
    public Transform RightHand => rightArm[2];
    public Transform LeftShoulder => leftArm[0];
    public Transform RightShoulder => rightArm[0];

    public ObraActor(string name, Animator source, Transform parent)
    {
        Root = new GameObject(name).transform;
        Root.SetParent(parent,false);
        animator = Object.Instantiate(source,Root);
        animator.gameObject.SetActive(true);
        animator.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        animator.transform.localScale = source.transform.lossyScale;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
        animator.SetFloat(Rate,1);
        animator.SetBool(Grounded,true);
        animator.Play("Idle",0,0);
        animator.Update(0);
        (bones,rest,hips,head,leftArm,rightArm,leftLeg,rightLeg,hipsRest,leftSole,rightSole) = Bind(animator.GetComponentsInChildren<Transform>());
    }

    // Sobre un Animator que sigue vivo y ya está en su pose de reposo: el jugador. Root lleva la medida real, sin la escala del cuerpo.
    public ObraActor(Animator live, Transform root)
    {
        Root = root;
        animator = live;
        (bones,rest,hips,head,leftArm,rightArm,leftLeg,rightLeg,hipsRest,leftSole,rightSole) =
            Bind(System.Array.FindAll(live.GetComponentsInChildren<Transform>(),b => b.name.StartsWith("mixamorig")));
        shown = new Quaternion[bones.Length];
        before = new Quaternion[bones.Length];
        clip = new Quaternion[bones.Length];
    }

    (Transform[],Quaternion[],Transform,Transform,Transform[],Transform[],Transform[],Transform[],Quaternion,Quaternion,Quaternion) Bind(Transform[] bones)
    {
        var rest = System.Array.ConvertAll(bones,b => b.localRotation);
        Transform Bone(string id) => System.Array.Find(bones,b => b.name.EndsWith(":"+id));
        Transform[] Limb(params string[] ids) => System.Array.ConvertAll(ids,Bone);
        var hips = Bone("Hips");
        var head = Bone("Neck");
        spine[0] = Bone("Spine"); spine[1] = Bone("Spine1"); spine[2] = Bone("Spine2");
        var leftArm = Limb("LeftArm","LeftForeArm","LeftHand");
        var rightArm = Limb("RightArm","RightForeArm","RightHand");
        var leftLeg = Limb("LeftUpLeg","LeftLeg","LeftFoot");
        var rightLeg = Limb("RightUpLeg","RightLeg","RightFoot");
        var still = Quaternion.Inverse(Root.rotation);
        return (bones,rest,hips,head,leftArm,rightArm,leftLeg,rightLeg,still*hips.rotation,still*leftLeg[2].rotation,still*rightLeg[2].rotation);
    }

    // ---- Sobre el Animator vivo: la pose se mezcla con lo que el clip acaba de poner, y cada cambio de acción se funde desde lo último que se vio.
    readonly Quaternion[] shown, before, clip;
    Vector3 shownHips, beforeHips;
    int action = -1;
    float fade, fadeLength;

    public void Blend(Pose pose, float weight)
    {
        if (weight <= 0) return;
        for (int i = 0; i < bones.Length; i++) clip[i] = bones[i].localRotation;
        var at = hips.localPosition;
        Draw(pose);
        if (weight >= 1) return;
        for (int i = 0; i < bones.Length; i++) bones[i].localRotation = Quaternion.Slerp(clip[i],bones[i].localRotation,weight);
        hips.localPosition = Vector3.Lerp(at,hips.localPosition,weight);
    }

    public void Settle(int now, float length, float dt)
    {
        if (action >= 0 && now != action)
        {
            System.Array.Copy(shown,before,shown.Length);
            beforeHips = shownHips;
            fade = fadeLength = length;
        }
        action = now;
        float old = fade > 0 ? Mathf.SmoothStep(0,1,fade/fadeLength) : 0;
        fade = Mathf.Max(0,fade-dt);
        for (int i = 0; i < bones.Length; i++)
        {
            if (old > 0) bones[i].localRotation = Quaternion.Slerp(bones[i].localRotation,before[i],old);
            shown[i] = bones[i].localRotation;
        }
        if (old > 0) hips.localPosition = Vector3.Lerp(hips.localPosition,beforeHips,old);
        shownHips = hips.localPosition;
    }

    // En pausa se sostiene lo último que se vio.
    public void Hold()
    {
        if (action < 0) return;
        for (int i = 0; i < bones.Length; i++) bones[i].localRotation = shown[i];
        hips.localPosition = shownHips;
    }

    public void Forget() { action = -1; fade = 0; }

    // Todo el cuerpo, con el eje en los pies.
    public void Tilt(float pitch, float roll)
    {
        var turn = Root.rotation*Quaternion.Euler(pitch,0,roll)*Quaternion.Inverse(Root.rotation);
        hips.SetPositionAndRotation(Root.position+turn*(hips.position-Root.position),turn*hips.rotation);
    }

    public void Twist(float torso, float neck)
    {
        foreach (var bone in spine) bone.rotation = Quaternion.AngleAxis(torso/3,Root.up)*bone.rotation;
        head.rotation = Quaternion.AngleAxis(neck,Root.up)*head.rotation;
    }

    public Quaternion Sole(int side) => Root.rotation*(side == 0 ? leftSole : rightSole);

    // Color de las prendas cuyo material empieza así.
    public void Dye(string material, Color color)
    {
        var cloth = new MaterialPropertyBlock();
        cloth.SetColor(Tint,color);
        foreach (var skin in animator.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var mats = skin.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
                if (mats[i] && mats[i].name.StartsWith(material)) skin.SetPropertyBlock(cloth,i);
        }
    }

    public void Paint(string part, Material finish)
    {
        foreach (var piece in animator.GetComponentsInChildren<MeshRenderer>(true))
            if (piece.name.Contains(part)) piece.sharedMaterial = finish;
    }

    public void Remove(string part)
    {
        foreach (var piece in animator.GetComponentsInChildren<Transform>(true))
            if (piece && piece.name.Contains(part)) Object.Destroy(piece.gameObject);
    }

    public void Place(Vector3 ground, float yaw) => Root.SetPositionAndRotation(ground,Quaternion.Euler(0,yaw,0));

    // Paso natural a esa velocidad. Lo que se incline o agarre después va encima.
    public void Walk(float metresPerSecond)
    {
        animator.enabled = true;
        animator.SetFloat(Speed,metresPerSecond);
    }

    public void Lean(float bend, float nod)
    {
        var side = Root.right;
        foreach (var bone in spine) bone.rotation = Quaternion.AngleAxis(bend/3,side)*bone.rotation;
        head.rotation = Quaternion.AngleAxis(nod,side)*head.rotation;
    }

    public void Take(Pose pose)
    {
        animator.enabled = false;
        Draw(pose);
    }

    void Draw(Pose pose)
    {
        for (int i = 0; i < bones.Length; i++) if (bones[i]) bones[i].localRotation = rest[i];
        var pelvis = Root.rotation*Quaternion.Euler(pose.turn);
        hips.SetPositionAndRotation(Root.TransformPoint(pose.hips),pelvis*hipsRest);
        Vector3 side = pelvis*Vector3.right, up = pelvis*Vector3.up;
        foreach (var bone in spine) bone.rotation = Quaternion.AngleAxis(pose.twist/3,up)*Quaternion.AngleAxis(pose.bend/3,side)*bone.rotation;
        head.rotation = Quaternion.AngleAxis(pose.nod,side)*head.rotation;
        void Step(Transform[] leg, Vector3 foot, float half)
        {
            foot = Root.TransformPoint(foot);
            // En el aire la pierna apunta a cualquier parte: la rodilla dobla siempre hacia su frente, sin darse vuelta.
            Reach(leg,foot,pose.air ? Vector3.Cross(foot-leg[0].position,side)+side*(half*.12f) : pelvis*new Vector3(half*.12f,.1f,1));
        }
        Step(leftLeg,pose.leftFoot,-1);
        Step(rightLeg,pose.rightFoot,1);
        // De pie la suela va plana; tendido, el pie sigue a la pierna.
        if (!pose.air && Mathf.Abs(pose.turn.x) < 40)
        {
            leftLeg[2].rotation = Root.rotation*leftSole;
            rightLeg[2].rotation = Root.rotation*rightSole;
        }
        GrabLeft(Root.TransformPoint(pose.left));
        GrabRight(Root.TransformPoint(pose.right));
    }

    public void GrabLeft(Vector3 point) => Reach(leftArm,point,Elbow(-1));
    public void GrabRight(Vector3 point) => Reach(rightArm,point,Elbow(1));

    // Los codos quedan abajo, atrás y hacia afuera del torso.
    Vector3 Elbow(int side)
    {
        var across = (rightArm[0].position-leftArm[0].position).normalized;
        var up = (head.position-spine[0].position).normalized;
        return across*(side*.8f)-up*.7f-Vector3.Cross(across,up)*.5f;
    }

    internal static void Reach(Transform[] limb, Vector3 target, Vector3 pole)
    {
        Transform a = limb[0], b = limb[1], c = limb[2];
        float upper = Vector3.Distance(a.position,b.position), lower = Vector3.Distance(b.position,c.position);
        var way = target-a.position;
        float distance = Mathf.Clamp(way.magnitude,Mathf.Abs(upper-lower)+.02f,upper+lower-.01f);
        var ahead = way.normalized;
        var side = Vector3.ProjectOnPlane(pole,ahead).normalized;
        float along = (upper*upper-lower*lower+distance*distance)/(2*distance);
        var joint = a.position+ahead*along+side*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
        a.rotation = Quaternion.FromToRotation(b.position-a.position,joint-a.position)*a.rotation;
        b.rotation = Quaternion.FromToRotation(c.position-b.position,a.position+ahead*distance-b.position)*b.rotation;
    }

    public void Show(bool on)
    {
        if (Root.gameObject.activeSelf != on) Root.gameObject.SetActive(on);
    }
}

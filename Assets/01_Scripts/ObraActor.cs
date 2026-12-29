using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

// Actor de una película. Camina con su Animator o toma poses dibujadas aquí: cadera, torso, manos y pies.
// Las medidas son metros reales desde el suelo, con el actor mirando hacia +z.
internal sealed class ObraActor
{
    public struct Pose
    {
        public Vector3 hips, turn;
        public float bend, twist, nod;
        public Vector3 left, right, leftFoot, rightFoot;
        // Grados que cierra cada falange. Cero: la mano como está en reposo.
        public float grip;
        // En el aire el pie sigue a la pierna; en el suelo la suela va plana.
        public bool air;
        // Brazos libres: left y right no son un punto sino grados desde el hombro (adelante, hacia afuera y codo). 0 cuelga, 90 al frente, 180 arriba.
        public bool free;

        public static Pose Stand => new() { hips = new(0,1.31f,0), left = new(-.36f,1.3f,.08f), right = new(.36f,1.3f,.08f),
            leftFoot = new(-.17f,.24f,0), rightFoot = new(.17f,.24f,0) };

        public static Pose Lerp(Pose a, Pose b, float t) => Mix(a,b,Mathf.SmoothStep(0,1,t));

        // Sin frenar en los extremos: para encadenar poses.
        public static Pose Mix(Pose a, Pose b, float t) => new() { hips = Vector3.LerpUnclamped(a.hips,b.hips,t), turn = Vector3.LerpUnclamped(a.turn,b.turn,t), bend = Mathf.LerpUnclamped(a.bend,b.bend,t),
            twist = Mathf.LerpUnclamped(a.twist,b.twist,t), nod = Mathf.LerpUnclamped(a.nod,b.nod,t), left = Vector3.LerpUnclamped(a.left,b.left,t), right = Vector3.LerpUnclamped(a.right,b.right,t),
            leftFoot = Vector3.LerpUnclamped(a.leftFoot,b.leftFoot,t), rightFoot = Vector3.LerpUnclamped(a.rightFoot,b.rightFoot,t), grip = Mathf.LerpUnclamped(a.grip,b.grip,t), air = t < .5f ? a.air : b.air, free = a.free };

        // La misma pose hacia el otro lado.
        public Pose Mirrored()
        {
            static Vector3 Flip(Vector3 v) => new(-v.x,v.y,v.z);
            return new Pose { hips = Flip(hips), turn = new(turn.x,-turn.y,-turn.z), bend = bend, twist = -twist, nod = nod,
                left = free ? right : Flip(right), right = free ? left : Flip(left), leftFoot = Flip(rightFoot), rightFoot = Flip(leftFoot), grip = grip, air = air, free = free };
        }
    }

    static readonly int Speed = Animator.StringToHash("Speed"), Rate = Animator.StringToHash("LocomotionRate"), Grounded = Animator.StringToHash("Grounded");
    // La escala de Maikol en el mundo: las poses están escritas para su cuerpo.
    internal const float PlayerScale = 1.51304f;
    public readonly Transform Root;
    public readonly Animator animator;
    public readonly Rostro Face;
    public readonly Mirada Look;
    readonly Transform[] bones, spine = new Transform[3];
    readonly Quaternion[] rest;
    readonly Transform hips, head;
    internal readonly Transform[] leftArm, rightArm, leftLeg, rightLeg;
    readonly Quaternion hipsRest, leftSole, rightSole;
    // Cuánto más ancho de hombros que Maikol: las manos de las poses se abren lo mismo, para no entrar al cuerpo.
    readonly float girth = 1;
    // Cuatro dedos por mano, tres falanges cada uno, y las clavículas.
    Transform[][] fingers;
    Transform[] collar, toes;
    // Los actores de película: cuánto doblan los dedos en reposo, para que la mano no quede tiesa.
    readonly float ease;
    // El hueso del antebrazo nace a mitad del bíceps, 11 cm antes del codo de la malla, y el brazo se doblaba donde no hay articulación.
    // Aquí el codo es el de la malla: elbow visto desde el brazo, hinge el mismo punto visto desde el antebrazo.
    const float ElbowGap = .25f;
    readonly Vector3[] elbow = new Vector3[2], hinge = new Vector3[2];
    // Giro que lleva "hacia la mano, hacia donde dobla" a los ejes de cada hueso.
    readonly Quaternion[] upperAxes = new Quaternion[2], lowerAxes = new Quaternion[2];
    // Un clon del jugador nace con el antebrazo ya corrido: vuelve al original.
    static (Animator of, Vector3 left, Vector3 right) authored;

    public Transform Hips => hips;
    public Transform Back => spine[2];
    public Transform Neck => head;
    public Transform LeftHand => leftArm[2];
    public Transform RightHand => rightArm[2];
    public Transform LeftShoulder => leftArm[0];
    public Transform RightShoulder => rightArm[0];

    public ObraActor(string name, Animator source, Transform parent)
    {
        Root = new GameObject(name).transform;
        Root.SetParent(parent,false);
        animator = Object.Instantiate(source,Root);
        Face = animator.GetComponent<Rostro>();
        Look = animator.GetComponent<Mirada>();
        // En la película la dirige el reloj, no la escena de donde se copió.
        if (Look) Look.enabled = false;
        animator.gameObject.SetActive(true);
        animator.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        // Más alto o más bajo que Maikol: la pose entera crece con el cuerpo, desde los pies.
        float size = source.transform.lossyScale.y/PlayerScale;
        if (Mathf.Abs(size-1) < .005f) size = 1;
        Root.localScale = Vector3.one*size;
        animator.transform.localScale = source.transform.lossyScale/size;
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.applyRootMotion = false;
        animator.SetFloat(Rate,1/size);
        animator.SetBool(Grounded,true);
        animator.Play("Idle",0,0);
        animator.Update(0);
        if (source == authored.of)
            foreach (var bone in animator.GetComponentsInChildren<Transform>())
                if (bone.name.EndsWith(":LeftForeArm")) bone.localPosition = authored.left; else if (bone.name.EndsWith(":RightForeArm")) bone.localPosition = authored.right;
        (bones,rest,hips,head,leftArm,rightArm,leftLeg,rightLeg,hipsRest,leftSole,rightSole) = Bind(animator.GetComponentsInChildren<Transform>());
        girth = Mathf.Max(1,Vector3.Distance(leftArm[0].position,rightArm[0].position)/(.568f*size));
        (shown,before,clip) = (new Quaternion[bones.Length],new Quaternion[bones.Length],new Quaternion[bones.Length]);
        // Sólo la malla de Maikol trae el codo corrido.
        Joints(source == authored.of ? ElbowGap : 0);
        toes = new[] { System.Array.Find(bones,b => b.name.EndsWith(":LeftToeBase")), System.Array.Find(bones,b => b.name.EndsWith(":RightToeBase")) };
        ease = 17;
    }

    // Sobre un Animator que sigue vivo y ya está en su pose de reposo: el jugador, o un vecino con gap en cero. Root lleva la medida real, sin la escala del cuerpo.
    public ObraActor(Animator live, Transform root, float gap = ElbowGap)
    {
        Root = root;
        animator = live;
        (bones,rest,hips,head,leftArm,rightArm,leftLeg,rightLeg,hipsRest,leftSole,rightSole) =
            Bind(System.Array.FindAll(live.GetComponentsInChildren<Transform>(),b => b.name.StartsWith("mixamorig")));
        (shown,before,clip) = (new Quaternion[bones.Length],new Quaternion[bones.Length],new Quaternion[bones.Length]);
        if (gap > 0) authored = (live,leftArm[1].localPosition,rightArm[1].localPosition);
        else girth = Mathf.Max(1,Vector3.Distance(leftArm[0].position,rightArm[0].position)/(.568f*root.lossyScale.y));
        Joints(gap);
    }

    // Clavículas, dedos y codos. gap: a qué parte del antebrazo está el codo de la malla.
    void Joints(float gap)
    {
        Transform Bone(string id) => System.Array.Find(bones,b => b.name.EndsWith(":"+id));
        collar = new[] { Bone("LeftShoulder"), Bone("RightShoulder") };
        fingers = new Transform[2][];
        string[] names = { "Index", "Middle", "Ring", "Pinky" };
        for (int side = 0; side < 2; side++)
        {
            fingers[side] = new Transform[12];
            for (int i = 0; i < 12; i++) fingers[side][i] = Bone((side == 0 ? "LeftHand" : "RightHand")+names[i/3]+(i%3+1));
            var arm = side == 0 ? leftArm : rightArm;
            hinge[side] = arm[2].localPosition*gap;
            // En la malla el brazo va recto: el codo queda en la misma línea, más allá del hueso.
            elbow[side] = arm[1].localPosition.normalized*(arm[1].localPosition.magnitude+hinge[side].magnitude);
            Straighten(side);
            Vector3 joint = arm[0].TransformPoint(elbow[side]), upper = (joint-arm[0].position).normalized, lower = (arm[2].position-joint).normalized;
            var fold = Vector3.ProjectOnPlane(lower,upper);
            if (fold.magnitude < .05f) fold = Vector3.ProjectOnPlane(Root.forward,upper);
            upperAxes[side] = Quaternion.Inverse(Quaternion.Inverse(arm[0].rotation)*Quaternion.LookRotation(upper,fold));
            lowerAxes[side] = Quaternion.Inverse(Quaternion.Inverse(arm[1].rotation)*Quaternion.LookRotation(lower,Vector3.ProjectOnPlane(fold,lower)));
        }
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

    // El antebrazo, donde le toca según cuánto está doblado. Hay que llamarlo cada vez que algo cambió su giro.
    void Straighten(int side)
    {
        var fore = (side == 0 ? leftArm : rightArm)[1];
        fore.localPosition = elbow[side]-fore.localRotation*hinge[side];
    }

    public void Elbows() { Straighten(0); Straighten(1); }

    // Los dos huesos del brazo, con el codo en joint y doblando hacia fold: el hombro gira entero, no sólo el antebrazo.
    void Extend(int side, Vector3 upper, Vector3 lower, Vector3 fold)
    {
        var arm = side == 0 ? leftArm : rightArm;
        arm[0].rotation = Quaternion.LookRotation(upper,Vector3.ProjectOnPlane(fold,upper))*upperAxes[side];
        arm[1].rotation = Quaternion.LookRotation(lower,Vector3.ProjectOnPlane(fold-upper,lower))*lowerAxes[side];
        Straighten(side);
    }

    void Torso(out Vector3 up, out Vector3 across, out Vector3 ahead)
    {
        up = (head.position-spine[0].position).normalized;
        across = Vector3.ProjectOnPlane(rightArm[0].position-leftArm[0].position,up).normalized;
        ahead = Vector3.Cross(across,up);
    }

    // La clavícula pone su parte: de cada tres grados que sube el brazo, casi uno es del hombro.
    void Shrug(int side, Vector3 way)
    {
        Torso(out var up,out _,out var ahead);
        way.Normalize();
        float half = side == 0 ? -1 : 1, lift = 34*Mathf.InverseLerp(30,165,Vector3.Angle(way,-up));
        collar[side].rotation = Quaternion.AngleAxis(half*lift,ahead)*Quaternion.AngleAxis(-half*13*Vector3.Dot(way,ahead),up)*collar[side].rotation;
    }

    void Swing(int side, Vector3 degrees)
    {
        Torso(out var up,out var across,out var ahead);
        var away = across*(side == 0 ? -1 : 1);
        float s = degrees.x*Mathf.Deg2Rad, p = degrees.y*Mathf.Deg2Rad, bend = degrees.z*Mathf.Deg2Rad;
        var upper = Mathf.Cos(p)*(Mathf.Sin(s)*ahead-Mathf.Cos(s)*up)+Mathf.Sin(p)*away;
        // Hacia donde dobla el codo: adelante si cuelga, arriba si apunta al frente, y siempre un poco hacia adentro.
        var fold = Vector3.ProjectOnPlane(Mathf.Sin(s)*up+Mathf.Cos(s)*ahead-.3f*away,upper).normalized;
        Shrug(side,upper);
        Extend(side,upper,Mathf.Cos(bend)*upper+Mathf.Sin(bend)*fold,fold);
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
        Elbows();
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
        Elbows();
    }

    // En pausa se sostiene lo último que se vio.
    public void Hold()
    {
        if (action < 0) return;
        for (int i = 0; i < bones.Length; i++) bones[i].localRotation = shown[i];
        hips.localPosition = shownHips;
        Elbows();
    }

    public void Forget() { action = -1; fade = 0; }

    // ---- Clips de Mixamo leídos cuadro a cuadro. Los giros sirven tal cual, porque el esqueleto es el mismo; los largos no: por eso
    // se anota aparte por dónde pasan la cadera, las manos y los pies, y quien dibuja los busca con las medidas de Maikol.
    public sealed class Reel
    {
        internal Quaternion[][] turns;
        internal Vector3[][] points;
        internal float length;

        internal (int, int, float) Frame(float seconds)
        {
            float at = Mathf.Clamp01(seconds/length)*(turns.Length-1);
            int from = Mathf.Min((int)at,turns.Length-2);
            return (from,from+1,at-from);
        }

        // 0 cadera, 1 y 2 manos, 3 y 4 pies: izquierda y derecha.
        public Vector3 At(int point, float seconds, bool mirrored = false)
        {
            var (a,b,t) = Frame(seconds);
            if (mirrored && point > 0) point = (point-1^1)+1;
            var at = Vector3.Lerp(points[a][point],points[b][point],t);
            if (mirrored) at.x = -at.x;
            return at;
        }
    }

    // El hueso del otro lado, y cuáles son de las piernas.
    int[] twin;
    bool[] low;

    public Reel Load(AnimationClip clip)
    {
        if (!clip) return null;
        var body = animator.transform;
        var kept = System.Array.ConvertAll(bones,b => (b.localPosition,b.localRotation,b.localScale));
        twin ??= System.Array.ConvertAll(bones,b => System.Array.FindIndex(bones,o => o.name == (b.name.Contains(":Left") ? b.name.Replace(":Left",":Right") : b.name.Replace(":Right",":Left"))));
        low ??= System.Array.ConvertAll(bones,b => b.IsChildOf(leftLeg[0]) || b.IsChildOf(rightLeg[0]));
        Transform[] ends = { hips, leftArm[2], rightArm[2], leftLeg[2], rightLeg[2] };
        int count = Mathf.Max(2,Mathf.RoundToInt(clip.length*clip.frameRate)+1);
        var reel = new Reel { length = clip.length, turns = new Quaternion[count][], points = new Vector3[count][] };
        for (int f = 0; f < count; f++)
        {
            clip.SampleAnimation(body.gameObject,clip.length*f/(count-1));
            reel.turns[f] = System.Array.ConvertAll(bones,b => b.localRotation);
            reel.points[f] = System.Array.ConvertAll(ends,e => body.InverseTransformPoint(e.position));
        }
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i].SetLocalPositionAndRotation(kept[i].Item1,kept[i].Item2);
            bones[i].localScale = kept[i].Item3;
        }
        return reel;
    }

    // El clip, encima de lo que ya hay. La cadera la pone quien llama. Sin piernas, sólo de la cintura para arriba.
    public void Show(Reel reel, float seconds, bool mirrored, float weight, bool legs = true)
    {
        var (a,b,t) = reel.Frame(seconds);
        for (int i = 0; i < bones.Length; i++)
        {
            if (!legs && low[i]) continue;
            int from = mirrored ? twin[i] : i;
            var turn = Quaternion.Slerp(reel.turns[a][from],reel.turns[b][from],t);
            if (mirrored) (turn.y,turn.z) = (-turn.y,-turn.z);
            bones[i].localRotation = weight < 1 ? Quaternion.Slerp(bones[i].localRotation,turn,weight) : turn;
        }
        Elbows();
    }

    // Hacia dónde apunta ahora el codo o la rodilla.
    public Vector3 Bend(int side, bool arm)
    {
        var limb = arm ? side == 0 ? leftArm : rightArm : side == 0 ? leftLeg : rightLeg;
        var middle = arm ? limb[0].TransformPoint(elbow[side]) : limb[1].position;
        return middle-(limb[0].position+limb[2].position)*.5f;
    }

    // Todo el cuerpo, con el eje en los pies.
    public void Tilt(float pitch, float roll)
    {
        var turn = Root.rotation*Quaternion.Euler(pitch,0,roll)*Quaternion.Inverse(Root.rotation);
        hips.SetPositionAndRotation(Root.position+turn*(hips.position-Root.position),turn*hips.rotation);
    }

    public void Twist(float torso, float neck, float side = 0)
    {
        foreach (var bone in spine) bone.rotation = Quaternion.AngleAxis(torso/3,Root.up)*Quaternion.AngleAxis(side/3,Root.forward)*bone.rotation;
        head.rotation = Quaternion.AngleAxis(neck,Root.up)*head.rotation;
    }

    // El cuerpo baja y los pies no se mueven: lo doblan las rodillas.
    public void Sink(float depth, float bend)
    {
        Vector3 left = leftLeg[2].position, right = rightLeg[2].position, down = Root.up*depth;
        Quaternion leftTurn = leftLeg[2].rotation, rightTurn = rightLeg[2].rotation;
        Vector3 Knee(Transform[] leg) => leg[1].position-(leg[0].position+leg[2].position)*.5f+Root.forward*.25f;
        Vector3 leftKnee = Knee(leftLeg), rightKnee = Knee(rightLeg);
        hips.position -= down;
        Lean(bend,-bend*.7f);
        Reach(leftLeg,left,leftKnee);
        Reach(rightLeg,right,rightKnee);
        leftLeg[2].rotation = leftTurn;
        rightLeg[2].rotation = rightTurn;
    }

    // Hacia dónde apuntan los dedos y hacia dónde mira el dorso.
    void Palm(int side, out Vector3 ahead, out Vector3 back)
    {
        var joints = fingers[side];
        ahead = (joints[3].position-(side == 0 ? leftArm : rightArm)[2].position).normalized;
        back = Vector3.Cross(ahead,(joints[0].position-joints[9].position)*(side == 0 ? 1 : -1)).normalized;
    }

    // Gira la muñeca para que la palma asiente en lo que toca, y cierra los dedos.
    public void Hand(int side, Vector3 ahead, Vector3 back, float curl, float weight)
    {
        if (weight <= 0) return;
        var wrist = (side == 0 ? leftArm : rightArm)[2];
        Palm(side,out var pointing,out var facing);
        wrist.rotation = Quaternion.Slerp(Quaternion.identity,Quaternion.LookRotation(ahead,back)*Quaternion.Inverse(Quaternion.LookRotation(pointing,facing)),weight)*wrist.rotation;
        Close(side,curl*weight);
    }

    // Con el índice estirado, señala.
    public void Close(int side, float curl, bool pointing = false)
    {
        if (curl == 0) return;
        Palm(side,out var ahead,out var facing);
        var bend = Quaternion.AngleAxis(curl,Vector3.Cross(ahead,-facing));
        for (int i = pointing ? 3 : 0; i < 12; i++) fingers[side][i].rotation = bend*fingers[side][i].rotation;
    }

    public Quaternion Sole(int side) => Root.rotation*(side == 0 ? leftSole : rightSole);

    public void Place(Vector3 ground, float yaw) => Root.SetPositionAndRotation(ground,Quaternion.Euler(0,yaw,0));

    // Paso natural a esa velocidad. Lo que se incline o agarre después va encima.
    public void Walk(float metresPerSecond)
    {
        animator.enabled = true;
        animator.SetFloat(Speed,metresPerSecond);
        Elbows();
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

    // Poses clave en el tiempo: entre una y otra acelera y frena.
    public static Pose Track(float t, params (float at, Pose pose)[] keys)
    {
        int i = 0;
        while (i < keys.Length-2 && t > keys[i+1].at) i++;
        return Pose.Lerp(keys[i].pose,keys[i+1].pose,Mathf.InverseLerp(keys[i].at,keys[i+1].at,t));
    }

    // Al pasar de caminar a actuar, o de una escena a otra, el cuerpo llega desde lo último que se vio.
    public void Settle(int now) => Settle(now,.18f,Time.deltaTime);

    // Una acción que se mueve por partes: la cadera manda, el torso la sigue, después los brazos y al final la cabeza.
    public void Act(System.Func<float,Pose> action, float t)
    {
        Pose pose = action(t), torso = action(t-.05f), arms = action(t-.08f);
        (pose.bend,pose.twist,pose.left,pose.right,pose.nod) = (torso.bend,torso.twist,arms.left,arms.right,action(t-.12f).nod);
        Take(pose);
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
        bool standing = !pose.air && Mathf.Abs(pose.turn.x) < 40;
        if (toes != null && standing)
        {
            Plant(0,leftLeg,pose.leftFoot);
            Plant(1,rightLeg,pose.rightFoot);
        }
        else
        {
            Step(leftLeg,pose.leftFoot,-1);
            Step(rightLeg,pose.rightFoot,1);
        }
        // El pie que quedó atrás despega el talón y se apoya en la punta; las puntas miran un poco hacia afuera.
        void Plant(int side, Transform[] leg, Vector3 foot)
        {
            float half = side == 0 ? -1 : 1, heel = Mathf.Clamp((pose.hips.z-foot.z-.26f)*105,0,44);
            Step(leg,foot+Vector3.up*(.2f*Mathf.Sin(heel*Mathf.Deg2Rad)),half);
            leg[2].rotation = Root.rotation*Quaternion.Euler(heel,half*9,0)*(side == 0 ? leftSole : rightSole);
            toes[side].rotation = Quaternion.AngleAxis(-heel,leg[2].rotation*Quaternion.Inverse(side == 0 ? leftSole : rightSole)*Vector3.right)*toes[side].rotation;
        }
        // De pie la suela va plana; tendido, el pie sigue a la pierna.
        if (toes == null && standing)
        {
            leftLeg[2].rotation = Root.rotation*leftSole;
            rightLeg[2].rotation = Root.rotation*rightSole;
        }
        if (pose.free)
        {
            Swing(0,pose.left);
            Swing(1,pose.right);
        }
        else
        {
            pose.left.x *= girth;
            pose.right.x *= girth;
            Vector3 leftHand = Root.TransformPoint(pose.left), rightHand = Root.TransformPoint(pose.right);
            Shrug(0,leftHand-leftArm[0].position);
            Shrug(1,rightHand-rightArm[0].position);
            GrabLeft(leftHand);
            GrabRight(rightHand);
        }
        Close(0,pose.grip+ease);
        Close(1,pose.grip+ease);
    }

    public void GrabLeft(Vector3 point) => Grab(0,point,Elbow(0,point));
    public void GrabRight(Vector3 point) => Grab(1,point,Elbow(1,point));

    // La mano en ese punto, con el codo hacia pole.
    public void Grab(int side, Vector3 target, Vector3 pole)
    {
        var arm = side == 0 ? leftArm : rightArm;
        Vector3 from = arm[0].position, joint = arm[0].TransformPoint(elbow[side]), way = target-from;
        float upper = Vector3.Distance(from,joint), lower = arm[1].TransformVector(arm[2].localPosition-hinge[side]).magnitude;
        var middle = Joint(way,upper,lower,pole,out float distance);
        // El brazo gira según hacia dónde dobló de verdad; el codo pedido sólo decide cuando está casi estirado.
        var fore = (way.normalized*distance-middle).normalized;
        Extend(side,middle.normalized,fore,fore-.05f*pole.normalized);
    }

    // El puño cerrado en torno a un palo que pasa por point: la muñeca queda detrás y los dedos lo rodean. back: hacia dónde mira el dorso.
    public void Hold(int side, Vector3 point, Vector3 along, Vector3 back, float curl)
    {
        var arm = side == 0 ? leftArm : rightArm;
        back = Vector3.ProjectOnPlane(back,along).normalized;
        var ahead = Vector3.Cross(along,back).normalized;
        if (Vector3.Dot(ahead,point-arm[0].position) < 0) ahead = -ahead;
        float palm = Vector3.Distance(fingers[side][3].position,arm[2].position);
        var wrist = point-ahead*(palm*.9f)+back*(palm*.3f);
        Grab(side,wrist,Elbow(side,wrist));
        Hand(side,ahead,back,curl,1);
    }

    // Los codos quedan abajo, atrás y hacia afuera del torso.
    Vector3 Elbow(int side, Vector3 point)
    {
        var across = (rightArm[0].position-leftArm[0].position).normalized;
        var up = (head.position-spine[0].position).normalized;
        Vector3 aside = across*(side == 0 ? -.8f : .8f)-Vector3.Cross(across,up)*.5f, pole = aside-up*.7f;
        if (toes == null) return pole;
        // Con la mano justo hacia donde apunta el codo no se sabe para dónde doblar y el brazo se daba vuelta: ahí el codo sube.
        float along = Vector3.Dot((point-(side == 0 ? leftArm : rightArm)[0].position).normalized,pole.normalized);
        return pole+up*(1.5f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.55f,.95f,along)));
    }

    // Dónde queda el codo o la rodilla, desde el origen de la extremidad.
    static Vector3 Joint(Vector3 way, float upper, float lower, Vector3 pole, out float distance)
    {
        distance = Mathf.Clamp(way.magnitude,Mathf.Abs(upper-lower)+.02f,upper+lower-.01f);
        var ahead = way.normalized;
        float along = (upper*upper-lower*lower+distance*distance)/(2*distance);
        return ahead*along+Vector3.ProjectOnPlane(pole,ahead).normalized*Mathf.Sqrt(Mathf.Max(0,upper*upper-along*along));
    }

    internal static void Reach(Transform[] limb, Vector3 target, Vector3 pole)
    {
        Transform a = limb[0], b = limb[1], c = limb[2];
        float upper = Vector3.Distance(a.position,b.position), lower = Vector3.Distance(b.position,c.position);
        var way = target-a.position;
        var joint = a.position+Joint(way,upper,lower,pole,out float distance);
        a.rotation = Quaternion.FromToRotation(b.position-a.position,joint-a.position)*a.rotation;
        b.rotation = Quaternion.FromToRotation(c.position-b.position,a.position+way.normalized*distance-b.position)*b.rotation;
    }

    // Un clip entero, parado en el segundo que diga la película.
    PlayableGraph film;
    AnimationClipPlayable reel;

    public void Play(AnimationClip clip, float seconds)
    {
        if (!film.IsValid())
        {
            animator.enabled = true;
            film = PlayableGraph.Create("Clip de la película");
            film.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            reel = AnimationClipPlayable.Create(film,clip);
            reel.SetApplyFootIK(false);
            AnimationPlayableOutput.Create(film,"Actor",animator).SetSourcePlayable(reel);
        }
        reel.SetTime(Mathf.Repeat(seconds,clip.length));
        film.Evaluate();
    }

    public void Release() { if (film.IsValid()) film.Destroy(); }

    public void Show(bool on)
    {
        if (Root.gameObject.activeSelf != on) Root.gameObject.SetActive(on);
    }
}

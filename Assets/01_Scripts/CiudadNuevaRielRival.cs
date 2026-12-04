using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(CharacterController), typeof(CombatTarget))]
public sealed class CiudadNuevaRielRival : MonoBehaviour
{
    public enum Behaviour { Idle, Investigate, Approach, Confront, Combat, Pursue, Search, LostTarget, Retreat }

    public Transform visual;
    public Animator animator;
    public Behaviour State { get; private set; }
    public bool SeesPlayer { get; private set; }
    public bool Withdrew => State == Behaviour.Retreat;
    public Vector3 LastKnown { get; private set; }
    public CombatTarget Target { get; private set; }

    static readonly int Speed = Animator.StringToHash("Speed");
    static readonly int Grounded = Animator.StringToHash("Grounded");
    static readonly int Rate = Animator.StringToHash("LocomotionRate");

    CharacterController body;
    CiudadNuevaRielEncounter encounter;
    Vector3 home;
    Quaternion homeFacing, visualRest;
    bool initialized, hasSpeed, hasGrounded, hasRate, hasSighting;
    int resolve, slot, arrivalNode, arrivalGoal;
    float unseen, nextContact, windup, stagger, approachSpeed, searchSeconds;
    Vector3 eye => transform.position + Vector3.up * (body.height * .82f);

    void Initialize()
    {
        if (initialized) return;
        initialized = true;
        home = transform.position;
        homeFacing = transform.rotation;
        body = GetComponent<CharacterController>();
        Target = GetComponent<CombatTarget>();
        if (visual != null) visualRest = visual.localRotation;
        if (animator == null) animator = GetComponentInChildren<Animator>(true);
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (var p in animator.parameters)
        {
            hasSpeed |= p.nameHash == Speed && p.type == AnimatorControllerParameterType.Float;
            hasGrounded |= p.nameHash == Grounded && p.type == AnimatorControllerParameterType.Bool;
            hasRate |= p.nameHash == Rate && p.type == AnimatorControllerParameterType.Float;
        }
    }

    public void Hide()
    {
        Initialize();
        Target.canBeLocked = false;
        SeesPlayer = false;
        State = Behaviour.Idle;
        gameObject.SetActive(false);
    }

    public void Enter(CiudadNuevaRielEncounter owner, int decision, int index, Vector3 destination)
    {
        Initialize();
        encounter = owner;
        slot = index;
        gameObject.SetActive(true);
        body.enabled = false;
        transform.SetPositionAndRotation(home, homeFacing);
        body.enabled = true;
        Target.canBeLocked = true;
        resolve = decision == 1 ? 3 : 2;
        approachSpeed = decision == 1 ? 3.6f : decision == 2 ? 2.85f : 2.5f;
        searchSeconds = owner.searchDuration * (1f + .12f * owner.AttentionTier);
        nextContact = (decision == 1 ? 1.6f : 2.8f) + slot * .55f;
        windup = stagger = unseen = 0f;
        hasSighting = SeesPlayer = false;
        LastKnown = destination;
        arrivalNode=NearestPoint(owner.navigationPoints,home);
        arrivalGoal=NearestPoint(owner.navigationPoints,destination);
        if(arrivalNode>=0 && arrivalGoal>=0 && arrivalNode!=arrivalGoal){
            int next=arrivalNode+(arrivalGoal>arrivalNode?1:-1);
            if(VisibleWalkSegment(home,owner.navigationPoints[next].position))arrivalNode=next;
        }
        State = Behaviour.Investigate;
        if (visual != null) visual.localRotation = visualRest;
        if (hasGrounded) animator.SetBool(Grounded, true);
        if (hasRate) animator.SetFloat(Rate, 1f);
        if (hasSpeed) animator.SetFloat(Speed, 0f);
    }

    public void Tick(float dt)
    {
        Vector3 before = transform.position;
        stagger = Mathf.Max(0f, stagger - dt);
        if (Withdrew)
        {
            MoveToward(home, 1.9f, dt);
            Present(before, dt);
            return;
        }
        var playerPoint = encounter.PlayerChest;
        Vector3 offset = playerPoint - eye;
        float distance = offset.magnitude;
        SeesPlayer = distance <= encounter.sightDistance + 1.5f * encounter.AttentionTier &&
            (distance <= encounter.contactRange || Vector3.Angle(transform.forward, offset) <= encounter.sightHalfAngle) &&
            HasClearViewOfPlayer();

        nextContact = Mathf.Max(0f, nextContact - dt);
        if (SeesPlayer)
        {
            bool first = !hasSighting;
            bool foundAgain = hasSighting && unseen >= .75f;
            hasSighting = true;
            unseen = 0f;
            LastKnown = encounter.PlayerFeet;
            if (first || foundAgain) encounter.OnSighted(this, foundAgain);
            if (stagger <= 0f) ApproachPlayer(distance, dt);
        }
        else
        {
            windup = 0f;
            bool arriving = !hasSighting && (LastKnown - transform.position).sqrMagnitude > 3f;
            unseen += dt;
            if (arriving && unseen < 50f) {
                State = Behaviour.Investigate;
                FollowEntryRoute(dt);
            }
            else if (unseen >= searchSeconds)
            {
                State = Behaviour.LostTarget;
            }
            else if (unseen < searchSeconds * .65f)
            {
                State = hasSighting ? Behaviour.Search : Behaviour.Investigate;
                MoveToward(LastKnown, approachSpeed * .75f, dt);
            }
            else
            {
                State = Behaviour.Search;
                transform.Rotate(0f, (slot % 2 == 0 ? 1f : -1f) * 65f * dt, 0f);
            }
        }
        Present(before, dt);
    }

    void FollowEntryRoute(float dt)
    {
        if(arrivalNode<0 || arrivalGoal<0 || arrivalNode==arrivalGoal){ MoveToward(LastKnown,approachSpeed,dt); return; }
        var next=encounter.navigationPoints[arrivalNode];
        if((next.position-transform.position).sqrMagnitude<.55f)arrivalNode+=arrivalGoal>arrivalNode?1:-1;
        MoveToward(encounter.navigationPoints[arrivalNode].position,approachSpeed,dt,true);
    }

    void ApproachPlayer(float distance, float dt)
    {
        if (distance > encounter.contactRange)
        {
            windup = 0f;
            State = distance > encounter.contactRange + 3f ? Behaviour.Pursue : Behaviour.Approach;
            MoveToward(LastKnown, approachSpeed, dt);
            return;
        }
        Face(LastKnown - transform.position, dt);
        if (windup > 0f)
        {
            windup -= dt;
            if (windup <= 0f)
            {
                encounter.ReceiveContact(this);
                nextContact = 2.0f + .3f * slot;
            }
        }
        else if (nextContact <= 0f)
        {
            State = Behaviour.Combat;
            windup = .72f;
            encounter.WarnContact(this);
        }
        else State = Behaviour.Confront;
    }

    public void Recoil()
    {
        resolve--;
        stagger = .52f;
        windup = 0f;
        Vector3 away = Vector3.ProjectOnPlane(transform.position - encounter.player.transform.position, Vector3.up).normalized;
        Vector3 ahead = transform.position + away * (body.radius + .18f);
        if (encounter.WalkableFloor(ahead, transform.position.y, transform, out _))
            body.Move(away * .18f);
        nextContact = Mathf.Max(nextContact, 1.1f);
        if (resolve > 0) return;
        State = Behaviour.Retreat;
        Target.canBeLocked = false;
        SeesPlayer = false;
    }

    public bool CanReachPlayer()
    {
        Vector3 target = encounter.PlayerChest;
        return !Withdrew && (target - eye).sqrMagnitude <= encounter.contactRange * encounter.contactRange &&
            encounter.ClearView(eye, target, transform, encounter.player.transform);
    }

    internal bool HasClearViewOfPlayer() =>
        encounter.ClearView(eye, encounter.PlayerChest, transform, encounter.player.transform);

    void MoveToward(Vector3 destination, float speed, float dt, bool authoredSegment = false)
    {
        Vector3 here = transform.position;
        Vector3 stepTarget = destination;
        if (!authoredSegment && !VisibleWalkSegment(here, destination))
        {
            Transform[] nodes = encounter.navigationPoints;
            int current = NearestPoint(nodes, here), goal = NearestPoint(nodes, destination);
            if (current < 0 || goal < 0) return;
            int next = current;
            if (current != goal)
            {
                int neighbour = current + (goal > current ? 1 : -1);
                if (nodes[neighbour] != null && VisibleWalkSegment(here, nodes[neighbour].position)) next = neighbour;
            }
            stepTarget = nodes[next].position;
        }
        Vector3 planar = Vector3.ProjectOnPlane(stepTarget - here, Vector3.up);
        float distance = planar.magnitude;
        if (distance <= .15f) return;
        Vector3 heading = planar / distance;
        Face(heading, dt);
        Vector3 step = heading * Mathf.Min(speed * dt, distance);
        // Check the floor beyond the front of the capsule before walking off a catwalk.
        if (!encounter.WalkableFloor(here + step + heading * body.radius, here.y, transform, out _)) return;
        body.Move(step + Vector3.down * (2.4f * dt));
    }

    bool VisibleWalkSegment(Vector3 from, Vector3 to)
    {
        Vector3 chest = Vector3.up * (body.height * .57f);
        float horizontal = Vector3.ProjectOnPlane(to - from, Vector3.up).magnitude;
        if (Mathf.Abs(to.y - from.y) > Mathf.Max(.7f, horizontal * .68f)) return false;
        if (!encounter.ClearView(from + chest, to + chest, transform, encounter.player.transform)) return false;
        // Even with an unobstructed view, two balconies can be separated by open air.
        int samples=Mathf.Max(1,Mathf.CeilToInt(horizontal/2f));
        for(int i=1;i<=samples;i++){
            var sample=Vector3.Lerp(from,to,i/(float)samples);
            if(!encounter.WalkableFloor(sample,sample.y,transform,out _))return false;
        }
        return true;
    }

    static int NearestPoint(Transform[] nodes, Vector3 position)
    {
        int best = -1;
        float bestDistance = float.MaxValue;
        if (nodes == null) return best;
        for (int i = 0; i < nodes.Length; i++)
        {
            if (nodes[i] == null) continue;
            float distance = (nodes[i].position - position).sqrMagnitude;
            if (distance >= bestDistance) continue;
            best = i;
            bestDistance = distance;
        }
        return best;
    }

    void Face(Vector3 direction, float dt)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude > .0001f)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(direction), 230f * dt);
    }

    void Present(Vector3 last, float dt)
    {
        float speed = Vector3.ProjectOnPlane(transform.position - last, Vector3.up).magnitude / Mathf.Max(.0001f, dt);
        if (hasSpeed) animator.SetFloat(Speed, Mathf.Clamp01(speed / 4.0f), .09f, dt);
        if (visual == null || visual == transform) return;
        float lean = stagger > 0f ? -17f : windup > 0f ? -11f : 0f;
        Quaternion pose = visualRest * Quaternion.Euler(lean, 0f, windup > 0f ? 8f : 0f);
        visual.localRotation = Quaternion.Slerp(visual.localRotation, pose, 1f - Mathf.Exp(-14f * dt));
    }
}

using UnityEngine;
using Pose = ObraActor.Pose;

// Gente que se instala: sentada en una banca, una silla o el suelo, o apoyada en una baranda. El objeto va en el suelo, bajo la cadera, y el eje azul es hacia donde mira.
[DisallowMultipleComponent, RequireComponent(typeof(Animator)), DefaultExecutionOrder(-10)]
public sealed class VecinoQuieto : MonoBehaviour
{
    // Asiento: las bancas y sillas de aquí son altas, así que las piernas cuelgan. Suelo: rodillas arriba. Baranda: de pie, de espaldas a ella.
    public enum Postura { Asiento, Suelo, Baranda }

    [SerializeField] Postura postura;
    [Tooltip("Metros del suelo al asiento.")]
    [SerializeField, Min(0)] float asiento;
    [Tooltip("Mueve las manos como quien conversa.")]
    [SerializeField] bool conversa;

    ObraActor actor;
    Renderer skin;
    float phase, seat;

    void Start()
    {
        var animator = GetComponent<Animator>();
        animator.SetBool("Grounded",true);
        animator.Play("Idle",0,0);
        animator.Update(0);
        var root = new GameObject("Medida").transform;
        root.SetParent(transform,false);
        root.localScale = Vector3.one/ObraActor.PlayerScale;
        actor = new ObraActor(animator,root,0);
        skin = GetComponentInChildren<SkinnedMeshRenderer>();
        seat = asiento/root.lossyScale.y;
        phase = Mathf.Repeat(transform.position.x*.37f+transform.position.z*.61f,1)*20;
        actor.Take(At(phase));
    }

    void LateUpdate()
    {
        if (skin.isVisible) actor.Take(At(Time.time+phase));
    }

    Pose At(float t)
    {
        float breath = Mathf.Sin(t*1.7f), slow = Mathf.Sin(t*.31f), drift = Mathf.Sin(t*.47f+1);
        var pose = Pose.Stand;
        pose.hips = new(0,seat+.2f,0);
        pose.twist = 5*slow;
        pose.nod = 3+4*drift;
        switch (postura)
        {
            case Postura.Asiento:
                // Los pies se mecen, cada uno a su ritmo. Las manos, según la persona: en el borde o sobre las piernas.
                bool lap = phase > 10;
                pose.air = true;
                pose.bend = (lap ? 14 : 7)+1.2f*breath;
                pose.leftFoot = new(-.15f,seat-.29f,.5f+.07f*Mathf.Sin(t*1.9f));
                pose.rightFoot = new(.15f,seat-.29f,.5f+.07f*Mathf.Sin(t*1.9f+2.2f));
                pose.left = lap ? new(-.17f,seat+.38f,.4f) : new(-.4f,seat+.12f,.2f);
                pose.right = lap ? new(.17f,seat+.38f,.42f) : new(.4f,seat+.12f,.2f);
                break;
            case Postura.Suelo:
                pose.turn = new(-14,0,0);
                pose.bend = 20+1.2f*breath;
                pose.leftFoot = new(-.2f,.24f,.62f);
                pose.rightFoot = new(.2f,.24f,.7f);
                pose.left = new(-.24f,.66f,.44f);
                pose.right = new(.24f,.66f,.48f);
                pose.grip = 18;
                break;
            default:
                pose.hips = new(.03f*slow,1.25f,0);
                pose.turn = new(-7,0,0);
                pose.bend = -2+1.2f*breath;
                pose.leftFoot = new(-.17f,.24f,.26f);
                pose.rightFoot = new(.2f,.24f,.36f);
                pose.left = new(-.3f,1.42f,.3f);
                pose.right = new(.3f,1.4f,.3f);
                break;
        }
        if (conversa)
        {
            // Habla por ratos: levanta una mano, la mueve y la vuelve a dejar.
            float says = Mathf.SmoothStep(0,1,Mathf.InverseLerp(.1f,.6f,Mathf.Sin(t*.7f)));
            var talk = pose.hips+new Vector3(.34f+.05f*Mathf.Sin(t*3.1f),.42f+.08f*Mathf.Sin(t*4.7f),.48f);
            pose.right = Vector3.Lerp(pose.right,talk,says);
            pose.nod += 4*says*Mathf.Sin(t*5.3f);
        }
        return pose;
    }
}

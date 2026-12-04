using UnityEngine;

public sealed class CiudadNuevaPoint : MonoBehaviour
{
    public CiudadNuevaWorld world;
    public CnEvent action;
    public bool volume;
    public string prompt;
    [TextArea] public string line;

    void OnTriggerEnter(Collider other)
    {
        if(volume && world && other==world.body) world.Visit(this);
    }

    // A pursuit can resolve while Maikol is already inside the return volume.
    void OnTriggerStay(Collider other)
    {
        if(volume && world && other==world.body && !world.mission.Has(action)) world.Visit(this);
    }

    void OnTriggerExit(Collider other)
    {
        if (action==CnEvent.Intro && world && other==world.body && world.mission.Act==CnAct.Workshop)
            world.mission.Signal(CnEvent.LeaveBase);
    }

    void OnDrawGizmosSelected()
    {
        var c=GetComponent<Collider>();
        if(!c)return;
        Gizmos.color=volume?Color.cyan:Color.yellow;
        Gizmos.DrawWireCube(c.bounds.center,c.bounds.size);
    }
}


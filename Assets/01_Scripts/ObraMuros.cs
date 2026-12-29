using System.Collections.Generic;
using UnityEngine;

// Muros secundarios, camino a la obra y dentro de ella: opcionales, dan respeto y nunca frenan la misión.
public sealed partial class ObraMission
{
    [Header("Muros secundarios")]
    [Tooltip("La pared de cada marca, con capa y tag Wall. Una pared larga puede llevar varias.")]
    [SerializeField] Collider[] murosLibres = new Collider[0];
    [Tooltip("La máscara de cada marca, en el mismo orden. En el juego aparece y se borra con el pulso del rastro.")]
    [SerializeField] Renderer[] mascarasMuros = new Renderer[0];
    [Tooltip("Cuántas de las primeras marcas son del camino a la obra. El resto cuenta al subir.")]
    [SerializeField, Min(0)] int marcasDelCamino;
    [Tooltip("Cuántas de las últimas marcas son del camino al auto rojo.")]
    [SerializeField, Min(0)] int marcasDelAuto;
    [Tooltip("Cuántas marcas, después de las del auto, son carteles que se pintan colgado en la subida.")]
    [SerializeField, Min(0)] int marcasDeLaFachada;

    // Metros alrededor de la máscara donde la pintura cuenta para esa marca.
    const float MarkReach = 3.4f, ExplainAt = 12;
    static readonly int MarkFlight = Shader.PropertyToID("_Flight"), MarkFade = Shader.PropertyToID("_Fade");
    HashSet<Vector3Int>[] freeInk;
    bool[] tagged;
    bool maskExplained;
    Material maskInk;
    MaterialPropertyBlock maskTurn;
    static readonly int MarkTurn = Shader.PropertyToID("_Turn");
    float taggedAt = float.NegativeInfinity;

    void PrepareFreeWalls()
    {
        freeInk = new HashSet<Vector3Int>[murosLibres.Length];
        for (int i = 0; i < freeInk.Length; i++) freeInk[i] = new HashSet<Vector3Int>();
        tagged = new bool[murosLibres.Length];
        foreach (var mask in mascarasMuros)
        {
            maskInk ??= new Material(mask.sharedMaterial);
            mask.sharedMaterial = maskInk;
            mask.enabled = false;
        }
        Physics.SyncTransforms();
        for (int i = 0; i < mascarasMuros.Length; i++) Loosen(mascarasMuros[i],murosLibres[i]);
    }

    // Puestas a mano: ninguna queda derecha ni en el mismo punto, y cada partida cambian.
    void Loosen(Renderer mask, Collider wall)
    {
        var mark = mask.transform;
        Vector3 home = mark.position, side = mark.right, up = mark.up;
        var straight = mark.rotation;
        float turn = 0;
        // Donde quepa entera: sin un poste, una ventana ni el borde de la pared cortándola.
        for (int tries = 0; tries < 80; tries++)
        {
            turn = Random.Range(7f,21f)*(Random.value < .5f ? -1 : 1);
            mark.rotation = Quaternion.AngleAxis(turn,mark.forward)*straight;
            // Si junto a su lugar no cabe, busca cada vez un poco más lejos.
            float room = .9f+tries*.02f;
            mark.position = home+side*Random.Range(-room,room)+up*Random.Range(-.45f,.45f);
            // Y con sitio delante para pararse a pintarla.
            var spot = mark.position-mark.forward*1.9f;
            if (LiesFlat(mark,wall) && !Physics.CheckCapsule(spot-Vector3.up*1.4f,spot,.7f,1 | 1 << 3 | 1 << 8,QueryTriggerInteraction.Ignore)) break;
            mark.position = home;
        }
        // Los chorreados siguen cayendo derechos.
        maskTurn ??= new MaterialPropertyBlock();
        maskTurn.SetFloat(MarkTurn,turn*Mathf.Deg2Rad);
        mask.SetPropertyBlock(maskTurn);
    }

    static bool LiesFlat(Transform mark, Collider wall)
    {
        float half = mark.lossyScale.x, depth = -1;
        for (int i = 0; i < 25; i++)
        {
            var spot = new Vector2(i%5-2,i/5-2)*(.5f*half);
            // La cara es redonda: las esquinas no cuentan.
            if (spot.magnitude > half*1.2f) continue;
            if (!Physics.Raycast(mark.position+mark.right*spot.x+mark.up*spot.y-mark.forward*.9f,mark.forward,out var hit,1.5f,~0,QueryTriggerInteraction.Ignore) ||
                hit.collider != wall) return false;
            if (depth < 0) depth = hit.distance;
            if (Mathf.Abs(hit.distance-depth) > .05f) return false;
        }
        return true;
    }

    bool Marking => CurrentStep == Step.Approach || CurrentStep == Step.Climb || CurrentStep == Step.Car || OnFacadeStep;
    bool OnFacadeStep => CurrentStep == Step.Ledge || CurrentStep == Step.Roof || CurrentStep == Step.FreePractice;
    bool OnFront(int i) => i >= mascarasMuros.Length-marcasDeLaFachada;
    bool Inside(int i) => i >= marcasDelCamino && i < mascarasMuros.Length-marcasDelAuto-marcasDeLaFachada;
    bool OnThisWay(int i) => OnFront(i) ? OnFacadeStep : CurrentStep == (i < marcasDelCamino ? Step.Approach : Inside(i) ? Step.Climb : Step.Car);
    bool AtMark(int i, Vector3 point) => (mascarasMuros[i].transform.position-point).sqrMagnitude < MarkReach*MarkReach;

    int MarkAt(Transform surface, Vector3 point)
    {
        for (int i = 0; i < murosLibres.Length; i++)
            if (!tagged[i] && OnThisWay(i) && murosLibres[i] && surface == murosLibres[i].transform && (OnFront(i) || AtMark(i,point))) return i;
        return -1;
    }

    void InkFreeWall(Transform surface, Vector3 point)
    {
        int i = MarkAt(surface,point);
        if (i >= 0) AddCell(freeInk[i],point,.2f);
    }

    void TagFreeWalls()
    {
        for (int i = 0; i < murosLibres.Length; i++)
        {
            if (tagged[i] || !OnThisWay(i) || !murosLibres[i]) continue;
            bool piece = HasFinishedPiece(murosLibres[i]) && (OnFront(i) || AtMark(i,quick.CurrentPiece.transform.position));
            if (freeInk[i].Count < FreeCells && !piece) continue;
            tagged[i] = true;
            taggedAt = Time.time;
            Reward("muro."+mascarasMuros[i].name,1,2);
        }
        ExplainMask();
    }

    // La primera vez que se pasa junto a una marca, la cámara la presenta.
    void ExplainMask()
    {
        if (maskExplained || CurrentStep != Step.Approach || !body.isGrounded || player.IsGraffitiMode() || !player.canMove) return;
        for (int i = 0; i < marcasDelCamino; i++)
        {
            var mark = mascarasMuros[i].transform;
            var eyes = body.bounds.center+Vector3.up;
            if ((mark.position-eyes).sqrMagnitude > ExplainAt*ExplainAt ||
                Physics.Linecast(eyes,mark.position-mark.forward*.3f,~0,QueryTriggerInteraction.Ignore)) continue;
            maskExplained = true;
            sequence.ShowMark(mark);
            return;
        }
    }

    // Las máscaras y el rastro son un solo pulso. En su presentación se ve sólo la que se explica; en la vista de la obra, todas las de adentro.
    void ShowMasks()
    {
        if (!maskInk) return;
        var shown = sequence.Mark;
        bool site = sequence.ShowsSite;
        float age = shown || site ? 10 : Marking ? wayfinder.PulseAge : -1;
        if (age >= 0)
        {
            maskInk.SetVector(MarkFlight,new Vector4(10,age,age,age));
            maskInk.SetFloat(MarkFade,shown || site ? 0 : wayfinder.PulseFade);
        }
        for (int i = 0; i < mascarasMuros.Length; i++)
            mascarasMuros[i].enabled = shown ? mascarasMuros[i].transform == shown : site ? Inside(i) : age >= 0 && !tagged[i] && OnThisWay(i);
    }

    // Las paredes son largas: el aviso sale sólo al mirar la marca de cerca.
    bool ShowFreeWall(bool painting)
    {
        if (Time.time-taggedAt < 3)
        {
            int done = 0, all = 0;
            for (int i = 0; i < tagged.Length; i++) if (OnThisWay(i)) { all++; if (tagged[i]) done++; }
            sticker.Show("TAG LISTO",OnFacadeStep ? $"Carteles: {done} de {all}" : $"Muros: {done} de {all}",painting ? SaveHint : "+ Respeto");
            return true;
        }
        if (player.IsOnLedge)
        {
            // Frente a un cartel, colgado o de pie en su pasarela.
            var board = player.Ledge ? player.Ledge.Board : null;
            int spot = board ? System.Array.IndexOf(murosLibres,board) : -1;
            if (spot < 0 || tagged[spot] || !painting && Vector3.ProjectOnPlane(mascarasMuros[spot].transform.position-player.transform.position,Vector3.up).magnitude > 4) return false;
            sticker.Show("TAPA EL CARTEL",painting ? Inked(board,freeInk[spot],FreeCells) : "Deja tu tag",
                painting ? PaintHint(board,true) : enterHint);
            return true;
        }
        if (player.IsClimbing() || player.IsParkouring()) return false;
        int mark = aim.CanDetectGraffitiSurface() && aim.GetHit().distance <= 7 ? MarkAt(aim.GetHit().collider.transform,aim.GetHit().point) : -1;
        if (mark < 0)
        {
            // Con la lata en la mano siempre se dice cómo guardarla.
            if (painting) sticker.Show("PRÁCTICA LIBRE","Pinta a tu ritmo",SaveHint);
            return painting;
        }
        sticker.Show("MURO LIBRE",painting ? Inked(murosLibres[mark],freeInk[mark],FreeCells) : "Deja tu tag",PaintHint(murosLibres[mark],painting));
        return true;
    }
}

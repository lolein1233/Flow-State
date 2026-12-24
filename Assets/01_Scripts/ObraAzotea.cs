using System.Collections;
using UnityEngine;

// El final del tutorial: los tres carteles de la azotea, en orden, y la invitación de Feña y Toño.
public sealed partial class ObraMission
{
    [Header("Los carteles de la azotea")]
    [Tooltip("Lo que se pinta de cada cartel, en el orden en que hay que hacerlos.")]
    [SerializeField] Collider[] cartelesAzotea = new Collider[0];
    [Tooltip("Al pie de la escala de cada cartel, mirando hacia ella.")]
    [SerializeField] Transform[] escalasAzotea = new Transform[0];
    [SerializeField] ObraSequence.Invitacion invitacion;

    static readonly string[] BoardSpots = { "El de la derecha", "El de la izquierda", "Falta el del fondo" };
    public bool Finished { get; private set; }

    Collider Board => cartelesAzotea[Mathf.Min(routeIndex,cartelesAzotea.Length-1)];
    bool AtBoard => Feet > Board.bounds.min.y-1.2f && PlanarDistance(Board.transform) < 10;
    // La cara que mira a la calle: la que se pinta desde la pasarela.
    bool FacesStreet(Vector3 point) => Vector3.Dot(point-Board.transform.position,Board.transform.forward) > 0;

    void ReachRoof()
    {
        lastLedge=null;
        if (cartelesAzotea.Length == 0) { ChangeStep(Step.FreePractice); return; }
        recovery=subida[subida.Length-1];
        marked=false;
        districtInk.Clear();
        ChangeStep(Step.Roof);
    }

    void PaintRoof()
    {
        TagFreeWalls();
        if (!player.IsClimbing() && !player.IsParkouring() && Feet < escalasAzotea[0].position.y-9)
        {
            ResetToCheckpoint();
            return;
        }
        marked |= HasFinishedPiece(Board) && FacesStreet(quick.CurrentPiece.transform.position);
        // Se puede seguir sumando tinta: el cartel se entrega al guardar la lata.
        if (!marked || player.IsGraffitiMode() || !body.isGrounded) return;
        Reward("azotea"+routeIndex,2,3);
        recovery=escalasAzotea[routeIndex];
        marked=false;
        districtInk.Clear();
        if (routeIndex < cartelesAzotea.Length-1) { routeIndex++; return; }
        wayfinder.Hide(true);
        sequence.ShowInvitation(invitacion,barrio.lector);
    }

    void InkRoof(Transform surface, Vector3 point)
    {
        if (marked || surface != Board.transform || !FacesStreet(point)) return;
        AddCell(districtInk,point,.2f);
        marked = districtInk.Count >= SignCells;
    }

    // La pantalla ya quedó en negro: de aquí se vuelve al menú.
    IEnumerator Finish()
    {
        Finished = true;
        yield return new WaitForSecondsRealtime(1.5f);
        var menu = FindFirstObjectByType<PauseMenuController>();
        if (menu) menu.GoToMainMenu();
    }

    void ShowRoof(bool painting)
    {
        if (player.IsOnLedge)
        {
            if (!ShowFreeWall(painting)) sticker.Show("POR LA CORNISA","Vuelve a la azotea",player.LedgeHint);
            return;
        }
        string title = $"CARTEL {routeIndex+1} DE {cartelesAzotea.Length}";
        if (marked) sticker.Show(title,"Cartel listo",painting ? SaveHint : "Pisa la pasarela");
        else if (AtBoard) sticker.Show(title,painting ? wallLabels[Mathf.Min(districtInk.Count,SignCells)] : "Deja tu pieza",PaintHint(Board,painting));
        else if (player.IsClimbing()) sticker.Show(title,"Sube a la pasarela",HoldHint);
        else if (Near(escalasAzotea[routeIndex],4)) sticker.Show(title,"Sube la escala",GrabHint);
        else sticker.Show(title,BoardSpots[Mathf.Min(routeIndex,BoardSpots.Length-1)],TrailHint);
    }
}

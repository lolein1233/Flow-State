using UnityEngine;

// Los útiles se encuentran en el camino: los lápices en el pasaje, el rodillo junto a su primer muro.
public sealed partial class ObraMission
{
    [Header("Útiles y vista de la obra")]
    [SerializeField] ObraHerramienta lapices;
    [SerializeField] ObraHerramienta rodillo;
    [Tooltip("Al pisar esta zona, la cámara presenta la obra una vez. Se puede mover y estirar.")]
    [SerializeField] BoxCollider mirador;
    bool siteShown;

    bool Picking => lapices && lapices.Presenting || rodillo && rodillo.Presenting;
    bool NeedsRoller => rodillo && !rodillo.Taken;

    internal bool CanPick => CurrentStep != Step.Tutorial && !sequence.Playing && !Picking && player.CanUseBackpack && !player.IsGraffitiMode() &&
        !PauseMenuController.GameplayInputBlocked && !GraffitiBackpack.InputBlocked && !quick.BookOpen && !WorkerIsAlerted();

    // La letra de las películas, que no cambia con la del cartel.
    internal TMPro.TMP_FontAsset TextFont { get; private set; }
    internal TMPro.TMP_FontAsset CardFont => letraFichas ? letraFichas : TextFont;

    FichaTeclas keyCard;
    Step cardStep;

    internal FichaTeclas KeyCard(string titulo, string teclas, Color32 tono, float segundos) =>
        new(titulo,teclas,tono,segundos,letraRotulos ? letraRotulos : TextFont,CardFont);

    // Cómo pedir el rastro: una sola vez, después de los movimientos. Si la mochila se tomó antes, al salir a la calle.
    bool trailTaught;
    internal FichaTeclas TrailCard()
    {
        if (trailTaught) return null;
        trailTaught = true;
        return KeyCard("RASTRO","[V]  Marca el objetivo",ObraFicha.Paper,6);
    }

    // Una vez cada una: al llegar a la zona vigilada, cómo esconderse; en el cartel de la obra, cómo usar la libreta.
    void ShowKeyCards()
    {
        if (cardStep != CurrentStep)
        {
            cardStep = CurrentStep;
            keyCard?.Dispose();
            keyCard = CurrentStep == Step.Approach ? TrailCard() : CurrentStep == Step.Stealth ? KeyCard("SIGILO","[CTRL]  Agáchate     [SHIFT]  Apura     [X]  Escucha",ObraFicha.Mint,6.5f) :
                CurrentStep == Step.Sign ? KeyCard("LIBRETA","[I]  Mochila     [E]  Libreta     [CLIC]  Pinta     [MOUSE]  Guía",ObraFicha.Paper,8) : null;
        }
        // Ya con la lata en la mano, la tarjeta taparía el cartel.
        if (keyCard != null && CurrentStep == Step.Sign && player.IsGraffitiMode()) { keyCard.Dispose(); keyCard = null; }
        if (keyCard != null && !keyCard.Tick(PauseMenuController.GameplayInputBlocked || GraffitiBackpack.InputBlocked || sequence.Playing || Picking || quick.BookOpen ||
            CurrentStep == Step.Sign && notebookIn > 0)) keyCard = null;
    }

    // Tomar el rodillo cierra la zona de sigilo: lo que se pinte desde ahí ya cuenta.
    internal void Took(ObraHerramienta tool)
    {
        if (tool != rodillo || CurrentStep != Step.Stealth) return;
        recovery = infiltration[infiltration.Length - 1];
        ChangeStep(Step.Prime);
    }

    // Apenas se pisa la pasarela, la mochila se abre sola y señala la libreta. Una vez, salvo que algo la corte.
    float notebookIn = .2f;
    void ShowNotebook()
    {
        if (player.Backpack.GuideCut && notebookIn <= 0) notebookIn = .1f;
        if (notebookIn <= 0 || billboardComplete || quick.HasPreparedArtwork || quick.IsQuickMode || !body.isGrounded) return;
        notebookIn -= Time.deltaTime;
        if (notebookIn <= 0 && !player.Backpack.Guide(BackpackItem.Libreta)) notebookIn = .1f;
    }

    // El rastro lleva al banano, pero no obliga a volver si ya se pasó de largo.
    bool PencilsAhead => lapices && !lapices.Taken && routeIndex == 0 &&
        PlanarDistance(approach[0]) > Vector3.ProjectOnPlane(lapices.transform.position-approach[0].position,Vector3.up).magnitude-15;

    bool ShowPencils()
    {
        if (!PencilsAhead || PlanarDistance(lapices.transform) > 12) return false;
        sticker.Show("TUS LÁPICES","Toma el banano",lapices.AtHand ? TakeHint : TrailHint);
        return true;
    }

    bool PresentSite()
    {
        if (siteShown || !mirador || !body.isGrounded || player.IsGraffitiMode() || !player.canMove) return false;
        var feet = body.bounds.center;
        if ((mirador.ClosestPoint(feet)-feet).sqrMagnitude > .0001f) return false;
        siteShown = true;
        // Los tres primeros guardias de abajo; los demás cuidan los pisos.
        sequence.ShowSite(billboard,mascarasMuros[marcasDelCamino..^(marcasDelAuto+marcasDeLaFachada)],System.Array.FindAll(workers,w => w.transform.position.y < start.position.y+3));
        return true;
    }
}

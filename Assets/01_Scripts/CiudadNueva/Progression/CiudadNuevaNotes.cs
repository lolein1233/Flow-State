using System.Text;

public static class CiudadNuevaNotes
{
    public static string Objective(CnMissionState state)
    {
        switch (state.Act)
        {
            case CnAct.Offer: return "TALLER DE LA CREW\n\nLata me estaba esperando. Tengo que escuchar lo que pasó en la vía.";
            case CnAct.Workshop: return "I  /  GANARSE EL RESPETO\n\nPoner nuestro nombre en el cartel ocre que mira a la plaza. Puedo preparar las latas con Nina antes de salir.";
            case CnAct.Explore: return "II  /  EL BARRIO TIENE VIDA\n\nLlegar al pie de la torre. La fuente orienta desde la calle. Los techos y la vía bajo el puente también llegan.";
            case CnAct.Ascend: return "III  /  LLEGAR ARRIBA\n\nSubir por los descansos de la fachada hasta la pasarela del cartel ocre. Hay algo raro en esas manos de pintura blanca.";
            case CnAct.Paint: return "IV  /  EL CARTEL\n\nPintar con libertad. La pieza de RIEL, el panel lateral y la franja blanca dicen cosas distintas. Cuando esté listo, revisar qué quedará registrado y confirmar mi obra.";
            case CnAct.Conflict: return "V  /  RIEL APARECE\n\n" + Decision(state.Decision) + "\n\nPuedo aguantar en la pasarela o bajar y perderlos entre los accesos.";
            case CnAct.Revelation: return state.Has(CnEvent.PlazaReturn)
                ? "VI  /  LA CIUDAD SE ESTÁ BORRANDO\n\nQuedarme junto a la fuente y mirar lo que la cuadrilla hace al mural del puente."
                : "VI  /  LA CIUDAD SE ESTÁ BORRANDO\n\nBajar hacia la fuente. Llegó una cuadrilla al muro que da al puente.";
            case CnAct.Homecoming: return "VI  /  VOLVER A CASA\n\nContarle a Lata lo que vi en la plaza. Ya no se trata solamente de nuestra firma.";
            case CnAct.Complete: return "PISAR EL CIELO  /  COMPLETADA\n\n" + Decision(state.Decision) + "\n\n" + Encounter(state.Outcome) + "\n\nLa pieza sigue arriba. El muro del puente quedó blanco.";
            default: return "";
        }
    }

    public static string SideJobs(CnMissionState s)
    {
        string tag = s.Has(CnEvent.FirstTagPainted) ? "Mi firma quedó junto a los depósitos." :
            s.Has(CnEvent.FirstTagStart) ? "Dejar mi tag en el muro de los depósitos." : "Pasar por los depósitos de las azoteas.";
        string box = s.Has(CnEvent.BoxDelivery) ? "Entregué los materiales." :
            s.Has(CnEvent.BoxPickup) ? "Llevar la caja al quiosco de la fuente." :
            s.Has(CnEvent.Kiosk) ? "Buscar la caja junto a la escalera de servicio." : "Hablar con quien atiende el quiosco.";
        string mural = s.Has(CnEvent.Neighbor) ? "La vecina reconoció la cuadrilla de Ciudad Clara." :
            s.Has(CnEvent.Mural) ? "Preguntarle a la vecina qué había bajo el blanco." : "Mirar el muro junto a las gradas de la plaza.";
        return "LA PRIMERA FIRMA\n" + tag + "\n\nEL ENCARGO DEL QUIOSCO\n" + box + "\n\nMUROS DESAPARECIDOS\n" + mural;
    }

    public static string Discoveries(CnMissionState s)
    {
        var notes = new StringBuilder();
        if (s.Has(CnEvent.Mural)) notes.AppendLine("Se ve el mural antiguo bajo la pintura.");
        if (s.Has(CnEvent.Neighbor)) notes.AppendLine("La vecina vio llegar a Ciudad Clara.");
        if (s.Has(CnEvent.WhiteTags)) notes.AppendLine("Arriba también taparon los tags.");
        if (s.Has(CnEvent.Evidence)) notes.AppendLine("Los materiales llevan el sello de la cuadrilla.");
        if (s.Has(CnEvent.FalseSignature)) notes.AppendLine("Alguien imitó nuestra firma.");
        if (s.Has(CnEvent.Latch)) notes.AppendLine("El pestillo de servicio quedó abierto.");
        if (s.Has(CnEvent.SecretRoute)) notes.AppendLine("Anoté un paso alternativo por la vía.");
        if (s.Decision != CnDecision.None) notes.AppendLine(Decision(s.Decision));
        if (s.Outcome != CnOutcome.None) notes.AppendLine(Encounter(s.Outcome));
        if (notes.Length == 0) return "Todavía no tengo testimonios. Voy a mirar de cerca los muros que bajan hasta la plaza.";
        return notes.ToString().TrimEnd();
    }

    public static string Decision(CnDecision decision)
    {
        switch (decision)
        {
            case CnDecision.Overpaint: return "Pisé la pieza de RIEL.";
            case CnDecision.Respect: return "Pinté al lado y respeté su pieza.";
            case CnDecision.Expose: return "Expuse la firma falsa de Ciudad Clara.";
            default: return "";
        }
    }

    public static string Encounter(CnOutcome outcome) => outcome == CnOutcome.Defended
        ? "Me defendí en la pasarela." : outcome == CnOutcome.Escaped ? "Perdí a RIEL durante el descenso." : "";
}

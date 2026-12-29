using UnityEngine;
using Gesto = Rostro.Gesto;

// Qué cara pone cada uno en las películas. Todo sale del reloj y del texto en pantalla: la boca se mueve sólo con la línea propia.
internal sealed partial class ObraSequence
{
    [System.Serializable]
    public sealed class Reparto
    {
        [Tooltip("Ciudad Clara: sólo aparece en el callejón, llevándose al grafitero y después persiguiendo a Maikol.")]
        public Animator guardia;
        public Animator grafitero, brigada;
        [Tooltip("Los dos obreros que lo sorprenden al bajar y lo persiguen por el andamio.")]
        public Animator[] obreros;
    }

    string spoken, speaker = "", words = "";
    float spokenAt;

    void Listen()
    {
        if (dialogue.text == spoken) return;
        spoken = dialogue.text;
        spokenAt = time;
        // "<color=...>NOMBRE</color>   lo que dice"
        int open = spoken.IndexOf('>'), close = spoken.IndexOf("</color>");
        speaker = close > 0 ? spoken.Substring(open+1,close-open-1) : "";
        words = close > 0 ? spoken.Substring(close+8).Trim() : "";
    }

    void Face(Rostro face, string name, Gesto mood)
    {
        if (!face) return;
        Listen();
        if (name == speaker) face.Hablar(mood,words,time-spokenAt);
        else face.Poner(mood);
    }

    // Feña y Toño, en la calle y en la azotea. El que habla lleva el ánimo de su línea; el otro lo acompaña.
    void CrewFaces(Rostro fena, Rostro tono)
    {
        Listen();
        var mood = words.StartsWith("¡Maikol") || words.StartsWith("Desde la obra") || words.StartsWith("Y estos") || words.StartsWith("Esa mano") || words.StartsWith("Y las crews") ||
            words.StartsWith("¿Vienes") || words.StartsWith("Vamos") || words.StartsWith("Te esperamos") ? Gesto.Feliz :
            words.StartsWith("¿Tú eres") || words.StartsWith("Dicen que") ? Gesto.Sorpresa :
            words.StartsWith("Ya están") || words.StartsWith("Duró") ? Gesto.Enojo : Gesto.Neutral;
        var other = mood == Gesto.Feliz ? Gesto.Feliz : Gesto.Neutral;
        // El que escucha reacciona un poco después: si no, las cejas de los dos saltan en el mismo cuadro.
        void Turn(Rostro face, string name, bool listens)
        {
            if (listens && face && time-spokenAt < .35f) face.Poner(face.Ojos);
            else Face(face,name,listens ? other : mood);
        }
        Turn(fena,"FEÑA",speaker == "TOÑO");
        Turn(tono,"TOÑO",speaker == "FEÑA");
    }

    // Pinta tranquilo, lo encandilan, pelea en el suelo y al final se entrega.
    void ArrestFaces()
    {
        float t = time;
        Face(writer.Face,"GRAFITERO",t < Alert+.3f ? Gesto.Feliz : t < Pin ? Gesto.Sorpresa : t < March ? Gesto.Enojo : Gesto.Neutral);
        // El primero grita y ordena; el segundo dice lo del muro mientras vacía la mochila.
        bool wall = t > 11.4f && t < March;
        Face(grabber.Face,wall ? "-" : "CIUDAD CLARA",Gesto.Enojo);
        Face(looter.Face,wall ? "CIUDAD CLARA" : "-",t < March ? Gesto.Enojo : Gesto.Neutral);
    }

    // Conversan, se sorprenden al verlo y salen gritando detrás de él.
    void GuardFaces(float t)
    {
        for (int i = 0; i < sentries.Length; i++)
        {
            var face = sentries[i].Face;
            if (!face) continue;
            if (t < Spotted) { if (i == 0) face.Hablar(Gesto.Neutral,t); else face.Poner(Gesto.Neutral); }
            else if (t < Spotted+.4f) face.Poner(Gesto.Sorpresa);
            else Face(face,i == (t < Bolt ? 0 : 1) ? "OBRERO" : "-",Gesto.Enojo);
        }
    }
}

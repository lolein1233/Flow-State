using UnityEngine;

// La cara de un personaje. Ojos y boca se mueven por separado sobre una hoja de 2x2 expresiones, igual que los dos controles del rig en Blender.
[DisallowMultipleComponent]
public sealed class Rostro : MonoBehaviour
{
    // En el orden de la hoja: arriba izquierda, arriba derecha, abajo izquierda, abajo derecha.
    public enum Gesto { Neutral, Enojo, Feliz, Sorpresa }

    static readonly int Sheet = Shader.PropertyToID("_BaseMap_ST");
    const float LettersPerSecond = 15;
    // Lo que mueve la boca cuando se oye una voz sin texto en pantalla.
    const string Chatter = "oye, mira ese muro de la obra. dicen que lo pintan toda la noche, hay que estar atento. ";

    [Tooltip("La malla de la cara: su primer material son los ojos y el segundo la boca.")]
    [SerializeField] Renderer cara;
    [Tooltip("Expresión de partida. Se puede mirar en el editor sin darle a Play.")]
    [SerializeField] Gesto ojos, boca;
    [Tooltip("Con quién conversa mientras espera en la escena. Vacío: se queda con su expresión.")]
    [SerializeField] Rostro conversaCon;
    [Tooltip("El que parte hablando. El otro escucha.")]
    [SerializeField] bool parte;
    MaterialPropertyBlock block;

    public Gesto Ojos => ojos;
    public Gesto Boca => boca;

    void Awake() => Draw();
    void OnValidate() { if (cara) Draw(); }

    // Por turnos: uno habla y el otro escucha. Una película puede cambiar la cara después, en el mismo cuadro.
    void Update()
    {
        if (!conversaCon) return;
        const float turn = 3.4f;
        // Cada pareja a su tiempo: la suma de las dos posiciones es la misma para ambos.
        var pair = transform.position+conversaCon.transform.position;
        float now = Time.time+Mathf.Repeat(pair.x*.37f+pair.z*.61f,turn*4);
        int round = Mathf.FloorToInt(now/turn);
        float t = now-round*turn;
        var mood = round%4 < 2 ? Gesto.Neutral : Gesto.Feliz;
        if (round%2 == 0 == parte && t < turn-.8f) Hablar(mood,now);
        else Poner(ojos);
    }

    public void Poner(Gesto eyes, Gesto mouth)
    {
        if (eyes == ojos && mouth == boca) return;
        ojos = eyes;
        boca = mouth;
        Draw();
    }

    public void Poner(Gesto mood) => Poner(mood,mood);

    // La boca sigue las letras de lo que dice; al terminar vuelve a su ánimo.
    public void Hablar(Gesto mood, string words, float seconds) => Poner(mood,Mouth(mood,words,seconds));

    public void Hablar(Gesto mood, float seconds) => Hablar(mood,Chatter,Mathf.Repeat(seconds,Chatter.Length/LettersPerSecond));

    internal static Gesto Mouth(Gesto mood, string words, float seconds)
    {
        float read = seconds*LettersPerSecond;
        // Al terminar vuelve a su ánimo, pero el asombro no deja la boca abierta.
        if (read < 0 || read >= words.Length) return mood == Gesto.Sorpresa ? Gesto.Neutral : mood;
        // Una pose cada dos letras, y la vocal manda hasta la siguiente: a letra por letra la boca tirita.
        int at = Mathf.Min(words.Length-1,Mathf.FloorToInt(read*.5f)*2+1);
        for (int i = at; i >= 0 && i > at-3; i--)
            switch (char.ToLowerInvariant(words[i]))
            {
                case 'o': case 'ó': case 'u': case 'ú': return Gesto.Sorpresa;
                case 'a': case 'á': return mood == Gesto.Feliz ? Gesto.Feliz : Gesto.Sorpresa;
                // Enojado, la e se grita con la boca abierta.
                case 'e': case 'é': return mood == Gesto.Feliz ? Gesto.Feliz : mood == Gesto.Enojo ? Gesto.Sorpresa : Gesto.Enojo;
                case 'i': case 'í': case 'y': return mood == Gesto.Feliz ? Gesto.Feliz : Gesto.Enojo;
                case 'm': case 'b': case 'p': case '.': case ',': case '¿': case '¡': return Gesto.Neutral;
            }
        return Gesto.Neutral;
    }

    void Draw()
    {
        if (!cara) return;
        block ??= new MaterialPropertyBlock();
        for (int i = 0; i < 2; i++)
        {
            int cell = (int)(i == 0 ? ojos : boca);
            block.SetVector(Sheet,new Vector4(1,1,cell%2*.5f,cell/2*-.5f));
            cara.SetPropertyBlock(block,i);
        }
    }
}

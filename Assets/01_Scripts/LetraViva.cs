using TMPro;
using UnityEngine;

// Un texto cuyas letras se mueven de a una: caen, saltan y tiemblan como dibujadas a mano. Una regla dice qué hace cada letra según su edad.
internal sealed class LetraViva
{
    internal struct Gesto
    {
        public Vector2 shift;
        public float turn, size, alpha;
        public Color32 ink;
    }
    internal delegate Gesto Regla(int letra, float edad);

    readonly TMP_Text label;
    TMP_MeshInfo[] rest;
    float age;

    public LetraViva(TMP_Text texto) { label = texto; }

    public string Text { get; private set; }

    // Si sólo cambia el final, se corrige en el sitio: un porcentaje que avanza no reescribe la frase entera.
    public void Write(string value)
    {
        if (value == Text && rest != null) return;
        int kept = 0;
        while (Text != null && kept < Text.Length && kept < value.Length && Text[kept] == value[kept]) kept++;
        age = kept*2 >= value.Length && kept > 0 ? 99 : 0;
        Text = value;
        label.text = value;
        label.ForceMeshUpdate(true);
        // Un texto que nunca se ha prendido no tiene malla que copiar: se vuelve a escribir cuando se muestra.
        rest = label.textInfo.meshInfo[0].vertices == null ? null : label.textInfo.CopyMeshInfoVertexData();
    }

    public void Move(Regla rule, float dt)
    {
        if (rest == null) return;
        age += dt;
        var info = label.textInfo;
        // La malla se puede haber rehecho con otra cantidad de letras: se vuelve a leer.
        if (info.meshInfo.Length != rest.Length) { label.ForceMeshUpdate(true); rest = info.CopyMeshInfoVertexData(); }
        for (int i = 0; i < info.characterCount; i++)
        {
            var letter = info.characterInfo[i];
            if (!letter.isVisible) continue;
            int mesh = letter.materialReferenceIndex, first = letter.vertexIndex;
            var from = rest[mesh].vertices;
            var to = info.meshInfo[mesh].vertices;
            if (first+3 >= from.Length || first+3 >= to.Length) continue;
            var pose = rule(i,age);
            Vector3 middle = (from[first]+from[first+2])*.5f, shift = pose.shift;
            var turn = Quaternion.Euler(0,0,pose.turn);
            var ink = pose.ink;
            ink.a = (byte)(255*Mathf.Clamp01(pose.alpha));
            for (int j = first; j < first+4; j++)
            {
                to[j] = middle+shift+turn*((from[j]-middle)*pose.size);
                info.meshInfo[mesh].colors32[j] = ink;
            }
        }
        label.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
    }

    // Cae grande, se aplasta y queda: 0 no está, 1 en su sitio.
    public static float Stamp(float t, float big) => t < .6f ? Mathf.Lerp(big,.92f,t/.6f) : Mathf.Lerp(.92f,1,(t-.6f)/.4f);

    // Cuánto va en el aire esa letra en la ola que recorre el texto cada tantos segundos.
    public static float Hop(int letter, float clock, float every, float step = .045f, float length = .3f)
    {
        float t = (Mathf.Repeat(clock,every)-step*letter)/length;
        return t > 0 && t < 1 ? Mathf.Sin(t*Mathf.PI) : 0;
    }

    // Las tres manos del cartel de misión, que también usa la mochila.
    // El título: letras recortadas y pegadas una por una, ninguna derecha. Una ola las recorre cada tanto y un destello cuando cambia.
    public static Gesto Titular(int i, float since, float clock, float flash, float motion, Vector2 sway)
    {
        float t = motion > 0 ? Mathf.Clamp01((since-.07f-.028f*i)/.18f) : 1, hop = Hop(i,clock,4.2f), glow = Mathf.Clamp01(1.4f-Mathf.Abs(flash*24-i-2)*.45f);
        float lag = (.35f+.25f*Mathf.Sin(i*1.9f))*sway.x;
        return new() {
            shift = new(lag*.5f,1.6f*Mathf.Sin(i*2.4f)+motion*(9*hop+5*glow+.9f*Boil(i,clock))+sway.y*.3f*Mathf.Cos(i*1.3f)),
            turn = 2.6f*Mathf.Sin(i*4.1f)-lag*1.6f+motion*(1.2f*Boil(i+30,clock)-7*hop+24*(1-t)),
            size = Stamp(t,1.8f)+motion*(.1f*hop+.12f*glow), alpha = t > 0 ? 1 : 0,
            ink = Color32.Lerp(Color32.Lerp(MissionSticker.Cream,MissionSticker.Pink,motion*hop),MissionSticker.Mint,glow) };
    }

    // Escrito a mano, de corrido.
    public static Gesto Manuscrita(int i, float since, float clock, float motion)
    {
        float t = motion > 0 ? Mathf.Clamp01((since-.05f-.02f*i)/.14f) : 1;
        return new() { shift = new(-6*(1-t),-9*(1-t)+motion*.6f*Boil(i,clock,4)), turn = 14*(1-t)+motion*.8f*Boil(i+50,clock,4),
            size = Mathf.Lerp(.7f,1,t), alpha = t, ink = MissionSticker.Ink };
    }

    // La tecla late entre sus corchetes hasta que se aprieta; lo que hace va escrito al lado.
    public static Gesto Tecla(int i, float since, float clock, float motion, string text)
    {
        float t = motion > 0 ? Mathf.Clamp01((since-.04f-.018f*i)/.14f) : 1;
        int at = Mathf.Clamp(i,0,text.Length-1), open = text.LastIndexOf('[',at);
        bool key = open >= 0 && text.IndexOf(']',open) >= at;
        float beat = key ? motion*Hop(0,clock-.5f,1.5f,0,.36f)*(clock > .5f ? 1 : 0) : 0;
        return new() { shift = new(0,-9*(1-t)-5*beat), turn = 14*(1-t)+motion*.8f*Boil(i,clock,4),
            size = Mathf.Lerp(.7f,1,t)+(key ? .08f : 0)+.16f*beat, alpha = t, ink = MissionSticker.Ink };
    }

    // Temblor de dibujo animado a mano: cambia de golpe unas pocas veces por segundo. De -1 a 1.
    public static float Boil(int letter, float clock, float rate = 6) =>
        Mathf.Repeat(Mathf.Sin(letter*12.9898f+Mathf.Floor(clock*rate)*78.233f)*43758.547f,1)*2-1;
}

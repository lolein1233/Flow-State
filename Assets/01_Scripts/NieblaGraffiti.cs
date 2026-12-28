using TMPro;
using UnityEngine;

// Una nube de gas de aerosol que tapa una salida y avisa al que se acerca. Se copia, se mueve, se gira y se estira como cualquier objeto.
[ExecuteAlways, RequireComponent(typeof(MeshRenderer))]
public sealed class NieblaGraffiti : MonoBehaviour
{
    [SerializeField, Tooltip("Lo que dice al acercarse. Vacío, no dice nada.")] string mensaje = "Aún no puedes ir a este destino...";
    [SerializeField, Min(0), Tooltip("A cuántos metros de la nube aparece el mensaje.")] float distancia = 9;
    [SerializeField, Range(.2f,3)] float densidad = 1;
    [SerializeField] Color pintura1 = new(.957f,.18f,.439f), pintura2 = new(.306f,.918f,.769f), pintura3 = new(.48f,.27f,.95f);
    [SerializeField] TMP_FontAsset letra;

    static readonly int One = Shader.PropertyToID("_Uno"), Two = Shader.PropertyToID("_Dos"), Three = Shader.PropertyToID("_Tres"),
        Density = Shader.PropertyToID("_Density"), Playing = Shader.PropertyToID("_Playing");
    const float Seconds = 5;
    // Una sola tarjeta aunque haya varias nubes juntas.
    static NieblaGraffiti speaking;
    FPSController player;
    FichaTeclas card;
    bool told;

    void OnEnable() => Paint();
    void OnValidate() => Paint();

    void Paint()
    {
        var look = new MaterialPropertyBlock();
        look.SetColor(One,pintura1);
        look.SetColor(Two,pintura2);
        look.SetColor(Three,pintura3);
        look.SetFloat(Density,densidad);
        look.SetFloat(Playing,Application.isPlaying ? 1 : 0);
        GetComponent<MeshRenderer>().SetPropertyBlock(look);
    }

    // Metros de un punto a la nube; 0 adentro.
    public float Distance(Vector3 point)
    {
        var at = transform.InverseTransformPoint(point);
        for (int i = 0; i < 3; i++) at[i] = Mathf.Clamp(at[i],-.5f,.5f);
        return Vector3.Distance(point,transform.TransformPoint(at));
    }

    void LateUpdate()
    {
        if (!Application.isPlaying) return;
        if (card != null && !card.Tick(PauseMenuController.GameplayInputBlocked || GraffitiBackpack.InputBlocked)) Hush();
        if (!player && !(player = FindFirstObjectByType<FPSController>())) return;
        float away = Distance(player.transform.position);
        // Una vez por acercada: hay que alejarse para que lo repita.
        if (away > distancia*1.5f) { told = false; card?.Dismiss(); }
        if (told || away > distancia || !player.canMove || speaking || string.IsNullOrWhiteSpace(mensaje)) return;
        told = true;
        speaking = this;
        card = new FichaTeclas(mensaje,"",Seconds,letra ? letra : TMP_Settings.defaultFontAsset,letra ? letra : TMP_Settings.defaultFontAsset);
    }

    void Hush()
    {
        card?.Dispose();
        card = null;
        if (speaking == this) speaking = null;
    }

    void OnDisable() => Hush();
}

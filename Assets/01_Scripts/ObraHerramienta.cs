using System.Collections;
using TMPro;
using UnityEngine;

// Un útil único de la escena. Al tomarlo se desbloquea en la mochila y se presenta con su uso.
[DisallowMultipleComponent, DefaultExecutionOrder(170)]
public sealed class ObraHerramienta : MonoBehaviour
{
    [SerializeField] ObraMission obra;
    [SerializeField] BackpackItem util;
    [Tooltip("Lo que se ve y se recoge. Para cambiar el modelo, reemplaza a los hijos de este objeto: el tamaño se ajusta solo.")]
    [SerializeField] Transform modelo;
    [Tooltip("Cuánto más grande sale en la ficha. Sube si algo suelto, como una correa, lo achica.")]
    [SerializeField, Min(.1f)] float enFicha = 1;
    [Tooltip("Su zona de toma es el BoxCollider de este objeto.")]
    [SerializeField] CiudadNuevaWorldCue burbuja;
    [SerializeField] AudioClip sonido;
    [SerializeField] TMP_FontAsset rotulo;
    [Header("Ficha")]
    [SerializeField] string accion = "Tomar";
    [SerializeField] string nombre;
    [SerializeField, TextArea] string uso, diferencia;
    [SerializeField] string teclas;

    const float Contact = .3f, Reading = ObraFicha.Reading, Stow = .35f;
    BackpackInkImpact ink;
    ObraFicha card;
    // La pintura de su ficha, ya en la calle: lo rodea cuando alguien se acerca.
    FichaTrazo halo;
    Bounds box;

    public bool Taken { get; private set; }
    public bool Presenting { get; private set; }
    internal bool AtHand => !Taken && obra.CanPick && burbuja.InPickupZone(Body.bounds.center);
    CharacterController Body => obra.Player.GetComponent<CharacterController>();

    // Una escena sin útiles que encontrar conserva la mochila completa.
    void Start()
    {
        obra.Player.Backpack.Lock(util);
        box = FichaTrazo.Box(modelo);
        halo = new FichaTrazo(util);
    }

    void OnDestroy() => halo?.Dispose();

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.E)) TryTake();
    }

    void LateUpdate()
    {
        if (AtHand) burbuja.Show(obra.View,transform.position+Vector3.up*2.6f,accion);
        else burbuja.Hide(Presenting);
        if (Presenting) halo?.Hide();
        else halo?.Around(obra.View,box,Body.bounds.center,!Taken && obra.CurrentStep != ObraMission.Step.Tutorial);
    }

    public bool TryTake()
    {
        if (!AtHand) return false;
        Taken = Presenting = true;
        obra.Player.Backpack.Unlock(util);
        obra.Took(this);
        StartCoroutine(Present());
        return true;
    }

    IEnumerator Present()
    {
        var player = obra.Player;
        var view = obra.View.transform;
        // Reducido: sin destellos a pantalla completa y con todo más suave, pero nunca congelado.
        float motion = Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion",1));
        bool reduced = motion < .8f;
        player.SetTeleportTransition(true);
        player.canMove = player.GraffitiAvailable = false;

        box = FichaTrazo.Box(modelo);
        Vector3 origin = modelo.position, scale = modelo.localScale, middle = modelo.InverseTransformPoint(box.center);
        var rest = modelo.rotation;
        float half = Depth*Mathf.Tan(obra.View.fieldOfView*.5f*Mathf.Deg2Rad)*ObraFicha.Fit(obra.View);
        float fit = enFicha*half/Mathf.Max(.01f,box.extents.magnitude*1.6f);
        var face = Quaternion.LookRotation(Vector3.ProjectOnPlane(-view.forward,Vector3.up))*Quaternion.Euler(-12,24,14);
        card = new ObraFicha(obra.View,util,nombre,uso,diferencia,teclas,rotulo,obra.CardFont);

        for (float time = -Contact; time < Reading+Stow;)
        {
            if (PauseMenuController.GameplayInputBlocked)
            {
                ink?.Present(time,true);
                card.Hide();
                yield return null;
                continue;
            }
            if (card.Closing(time)) time = Reading;
            if (time >= 0 && ink == null)
            {
                ink = new BackpackInkImpact(modelo,box.size.y*1.4f*fit,-view.forward,sonido,reduced,util,Reading+.3f);
            }
            float lift = Mathf.SmoothStep(0,1,(time+Contact)/Contact);
            float stow = Mathf.Clamp01((time-Reading)/Stow);
            stow *= stow;
            float kick = motion*Mathf.Max(0,1-time/.3f)*lift;
            var turn = face*Quaternion.Euler(motion*5*Mathf.Sin(time*1.3f),motion*(16*Mathf.Sin(time*.9f)+60*kick),motion*-10*kick);
            modelo.rotation = Quaternion.Slerp(rest,turn,lift);
            modelo.localScale = scale*(Mathf.Lerp(1,fit,lift)*(1+.16f*kick)*Mathf.Lerp(1,.25f,stow));
            var held = view.position+view.rotation*new Vector3(BackpackInkImpact.Focus.x*half,BackpackInkImpact.Focus.y*half,Depth);
            var shoulder = Body.bounds.center+view.right*.48f-Vector3.up*.38f;
            var centre = Vector3.Lerp(Vector3.Lerp(box.center,held,lift),shoulder,stow);
            modelo.position += centre-modelo.TransformPoint(middle);
            ink?.Present(time,false);
            card.Show(time,motion);
            yield return null;
            time += Time.deltaTime;
        }
        modelo.gameObject.SetActive(false);
        modelo.SetPositionAndRotation(origin,rest);
        modelo.localScale = scale;
        Finish();
        player.Backpack.Take(util);
        // Y enseguida, dónde quedó guardado.
        for (int tries = 0; tries < 60 && !player.Backpack.Guide(util); tries++) yield return null;
    }

    internal const float Depth = 1.6f;

    void Finish()
    {
        if (!Presenting) return;
        Presenting = false;
        ink?.Release();
        ink = null;
        card?.Dispose();
        card = null;
        var player = obra ? obra.Player : null;
        if (!player) return;
        player.SetTeleportTransition(false);
        player.canMove = player.GraffitiAvailable = true;
    }

    void OnDisable()
    {
        StopAllCoroutines();
        Finish();
    }
}

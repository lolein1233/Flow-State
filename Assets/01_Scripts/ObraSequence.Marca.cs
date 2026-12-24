using UnityEngine;

// Presentación corta de las marcas secundarias: la cámara va del jugador a la máscara y vuelve.
internal sealed partial class ObraSequence
{
    const float MarkSeconds = 9.2f;
    public Transform Mark { get; private set; }

    public void ShowMark(Transform mark)
    {
        if (Playing) return;
        if (!screen) BuildOverlay();
        Mark = mark;
        ending = 3;
        official = paused = secondShot = false;
        LockShot();
        dialogue = Label(screen,0,-486,1550,76,print,39,Color.white);
        dialogue.fontStyle = TMPro.FontStyles.Bold;
        dialogue.outlineWidth = .25f;
        dialogue.outlineColor = Color.black;
        dialogue.text = "";
        if (hiss) sound.PlayOneShot(hiss,.3f);
    }

    void MarkShot()
    {
        float near = Ease(time/1.7f)*Ease((MarkSeconds-time)/1.3f);
        // El sello mira hacia -forward: de frente y apenas de lado.
        var close = Mark.position-Mark.forward*(4.6f-.5f*Ease(time/MarkSeconds))+Vector3.Cross(Vector3.up,Mark.forward)*(.7f*motion)+Vector3.up*.15f;
        var eye = Vector3.Lerp(initialPosition,close,near);
        var look = Quaternion.Slerp(initialRotation,Quaternion.LookRotation(Mark.position-close),near);
        camera.transform.SetPositionAndRotation(eye,look);
        camera.fieldOfView = Mathf.Lerp(initialFov,46,near);
        dialogue.text = time < .9f ? "" : time < 3.4f ? "¿Ves esta máscara en la pared?" :
            time < 6.1f ? "Marca un objetivo secundario: aquí puedes rayar." :
            time < MarkSeconds-.5f ? "No es obligatorio, pero te da respeto." : "";
    }
}

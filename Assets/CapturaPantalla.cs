using UnityEngine;
using System;
public class CapturaPantalla : MonoBehaviour
{
    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F12))
        {
            string nombre = "Captura_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png";
            ScreenCapture.CaptureScreenshot(nombre);
            Debug.Log("Captura guardada: " + nombre);
        }
    }
}

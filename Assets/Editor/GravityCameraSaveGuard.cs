using UnityEditor;
using UnityEngine;

/// <summary>
/// Evita que la escena se quede con las órbitas de la cámara de la partida.
/// Cinemachine tiene la opción "Save During Play": al salir del modo Play copia al editor los valores que tienen sus
/// cámaras en ese momento. GravityCamera cambia las órbitas del FreeLook mientras se juega (anillo bajo, espejo con la
/// gravedad invertida), así que sin este guardián esos valores acababan en la escena y el gizmo de Cinemachine
/// quedaba por debajo del jugador. Justo antes de que Cinemachine recoja el estado, se devuelven a los de la escena.
/// </summary>
[InitializeOnLoad]
public static class GravityCameraSaveGuard
{
    static GravityCameraSaveGuard()
    {
        SaveDuringPlay.SaveDuringPlay.OnHotSave += RestoreSceneValues;
    }

    private static void RestoreSceneValues()
    {
        foreach (GravityCamera camera in Object.FindObjectsOfType<GravityCamera>())
            camera.RestoreSceneValues();
    }
}

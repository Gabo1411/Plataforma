using UnityEditor;
using UnityEngine;

/// <summary>
/// Inspector de FloatingEarth: igual que el de siempre, pero avisa cuando se está en modo Play, porque
/// los cambios hechos en Play (estilo, tinte...) se descartan al detener el juego y no llegan a la escena.
/// </summary>
[CustomEditor(typeof(FloatingEarth))]
[CanEditMultipleObjects]
public class FloatingEarthEditor : Editor
{
    public override void OnInspectorGUI()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorGUILayout.HelpBox(
                "Estás en modo Play: lo que cambies aquí se pierde al detener el juego. " +
                "Detén el juego, elige el estilo y guarda la escena con Ctrl+S.",
                MessageType.Warning);
        }

        DrawDefaultInspector();
    }
}

using UnityEngine;


/// <summary>Llama a Controles.VigilarDispositivo cada frame (lo crea Controles solo, no hay que ponerlo en escena).</summary>
public class VigiaDispositivo : MonoBehaviour
{
    private void Update() => Controles.VigilarDispositivo();
}

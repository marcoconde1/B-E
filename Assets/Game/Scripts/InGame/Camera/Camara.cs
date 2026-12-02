using UnityEngine;
using Unity.Cinemachine;

public class Camara : MonoBehaviour
{
    [SerializeField] private GameObject targetPlayer;
    [SerializeField] private GameObject cinemachineVirtualCamera;
    [SerializeField] private ControladorCamara controladorCamara;

    private void OnTriggerStay2D(Collider2D other)
    {
        if (other.gameObject == targetPlayer)
        {
            controladorCamara.UpdateCamera(cinemachineVirtualCamera);
            //Debug.Log("¡El jugador ha entrado!");
        }
    }

}

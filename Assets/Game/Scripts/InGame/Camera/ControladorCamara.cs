using Unity.Cinemachine;
using UnityEngine;

public class ControladorCamara : MonoBehaviour
{
    public GameObject currentCamera;

    public void UpdateCamera(GameObject newCamera)
    {
        currentCamera.gameObject.SetActive(false);
        currentCamera = newCamera;
        currentCamera.gameObject.SetActive(true);
    }
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        
    }

    // Update is called once per frame
    void Update()
    {
        
    }
}

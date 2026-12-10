using System.Collections;
using UnityEngine;

public class OrbSwitchHandler : MonoBehaviour
{
    [SerializeField] private GameObject glassContainer;
    [SerializeField] private GameObject orbPrefab;
    [SerializeField] private AudioSource buttonSound;
    [SerializeField] private AudioSource glassSound;

    private void OnTriggerEnter(Collider other)
    {
        buttonSound.Play();
        
        StartCoroutine(SoundDelay());
        
        
    }

    private void OnTriggerExit(Collider other)
    {
        Destroy(orbPrefab);
        
    }
    
   IEnumerator SoundDelay()
   {
        glassSound.Play();
        
        yield return new WaitForSeconds(1);
        
        Destroy(glassContainer);
        
   }
    
    
}

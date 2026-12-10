using UnityEngine;
using System.Collections;

public class OrbSpawner : MonoBehaviour
{
    [SerializeField] private GameObject orbPrefab;
    [SerializeField] private Transform spawnPoint;
    [SerializeField] private float respawnTime = 1.5f;
    
    private GameObject activeOrb;
    
    private bool isWaitingToSpawn = false;
    
    void Update()
    {
        if (activeOrb == null && !isWaitingToSpawn)
        {
            StartCoroutine(SpawnAfterDelay());
        }
    }

    private IEnumerator SpawnAfterDelay()
    {
        isWaitingToSpawn = true;
        
        yield return new WaitForSeconds(respawnTime);

        activeOrb = Instantiate(orbPrefab, spawnPoint.position, spawnPoint.rotation);

        isWaitingToSpawn = false;
    }
}

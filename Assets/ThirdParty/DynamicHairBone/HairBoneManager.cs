using System.Collections.Generic;
using UnityEngine;

public class HairBoneManager : MonoBehaviour {

    [SerializeField] List<Transform> rootBones = new List<Transform>();
    [SerializeField] bool windSimulation = false;
    [SerializeField] float windSpeed = 1;

    List<HairChain> chains = new List<HairChain>();

    void Awake() {
        for(int i = 0; i < rootBones.Count; i++) {
            if(rootBones[i] == null) continue;

            HairChain chain = rootBones[i].GetComponent<HairChain>();
            if(chain == null) chain = rootBones[i].gameObject.AddComponent<HairChain>();

            chain.Initialize(rootBones[i]);
            chains.Add(chain);
        }
    }

    void LateUpdate() {
        float dt = Time.deltaTime;
        if(dt <= 0f) return;

        for(int i = 0; i < chains.Count; i++) {
            chains[i].SimulateStep(dt);
            if(windSimulation) {
                chains[i].gravity.x = Mathf.Sin(Time.time) * transform.right.x * windSpeed;
                chains[i].gravity.z = Mathf.Sin(Time.time) * transform.right.z * windSpeed;
            }
        }
    }
}
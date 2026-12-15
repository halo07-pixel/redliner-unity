using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class HairChain : MonoBehaviour {

    [SerializeField] float damping = 0.1f;
    [SerializeField] float stiffness = 0.25f;
    [SerializeField] public Vector3 gravity = new Vector3(0, -0.9f, 0);
    [SerializeField] Vector3 force;
    [SerializeField] int constraintIterations = 3;

    [SerializeField] bool drawGizmos = false;
    [SerializeField] float gizmosRadius = 0.02f;

    List<HairBone> hairBones = new List<HairBone>();

    List<int> childCount = new List<int>();

    public void Initialize(Transform rootBone) {
        hairBones.Clear();
        BuildBoneRecursive(rootBone, -1);

        childCount.Clear();
        for(int i = 0; i < hairBones.Count; i++) childCount.Add(0);
        for(int i = 0; i < hairBones.Count; i++) {
            int p = hairBones[i].parentIndex;
            if(p != -1) childCount[p]++;
        }

        for(int i = 0; i < hairBones.Count; i++) {
            if(hairBones[i].parentIndex == -1) continue;
            HairBone parent = hairBones[hairBones[i].parentIndex];
            Vector3 dir = hairBones[i].sourceTransform.position - parent.sourceTransform.position;
            hairBones[i].initialLocalDirection = dir.sqrMagnitude > 1e-8f ? dir.normalized : Vector3.down;
        }
    }

    public void SimulateStep(float deltaTime) {
        for(int i = 0; i < hairBones.Count; i++) {
            hairBones[i].targetPosition = hairBones[i].sourceTransform.position;
        }

        for(int i = 0; i < hairBones.Count; i++) {
            HairBone bone = hairBones[i];

            if(bone.parentIndex == -1) {
                bone.previousPosition = bone.currentPosition;
                bone.currentPosition = bone.targetPosition;
                continue;
            }

            Vector3 velocity = (bone.currentPosition - bone.previousPosition) * (1f - damping);
            Vector3 newPosition = bone.currentPosition + velocity + gravity * (deltaTime * deltaTime) + force * (deltaTime * deltaTime);
            newPosition = Vector3.Lerp(newPosition, bone.targetPosition, stiffness);
            bone.previousPosition = bone.currentPosition;
            bone.currentPosition = newPosition;
        }

        for(int iter = 0; iter < constraintIterations; iter++) {
            DistanceConstraint();
        }

        ApplyToTransforms();
    }

    void DistanceConstraint() {
        for(int i = 0; i < hairBones.Count; i++) {
            HairBone bone = hairBones[i];
            if(bone.parentIndex == -1) continue;

            HairBone parent = hairBones[bone.parentIndex];

            Vector3 delta = bone.currentPosition - parent.currentPosition;
            float dist = delta.magnitude;

            Vector3 direction = dist > 1e-6f ? delta / dist : bone.initialLocalDirection;

            bone.currentPosition = parent.currentPosition + direction * bone.boneLength;
        }
    }

    void ApplyToTransforms() {
        for(int i = 0; i < hairBones.Count; i++) {
            HairBone bone = hairBones[i];
            if(bone.parentIndex == -1) continue;

            HairBone parent = hairBones[bone.parentIndex];

            if(childCount[bone.parentIndex] == 1) {
                Vector3 currentDir = bone.currentPosition - parent.currentPosition;
                if(currentDir.sqrMagnitude > 1e-8f) {
                    currentDir.Normalize();

                    Quaternion delta = Quaternion.FromToRotation(bone.initialLocalDirection, currentDir);
                    parent.sourceTransform.rotation = delta * parent.initialRotation;
                }
            }

            bone.sourceTransform.position = bone.currentPosition;
        }
    }

    void BuildBoneRecursive(Transform currentTransform, int parentIndex) {
        float boneLength;
        if(parentIndex == -1) {
            boneLength = 0f;
        } else {
            Transform parentTransform = hairBones[parentIndex].sourceTransform;
            boneLength = Vector3.Distance(parentTransform.position, currentTransform.position);
        }

        hairBones.Add(new HairBone(currentTransform, boneLength, parentIndex));
        int myIndex = hairBones.Count - 1;

        if(currentTransform.childCount > 1) {
            Debug.LogWarning($"[HairChain] Bone '{currentTransform.name}' has {currentTransform.childCount} children (branching) - rotation will be skipped at this point, only position will be updated.", currentTransform);
        }

        for(int i = 0; i < currentTransform.childCount; i++) {
            BuildBoneRecursive(currentTransform.GetChild(i), myIndex);
        }
    }

    void OnDrawGizmos() {
        if(!drawGizmos) return;
        Gizmos.color = Color.yellow;
        for(int i = 0; i < hairBones.Count; i++) {
            Gizmos.DrawWireSphere(hairBones[i].sourceTransform.position, gizmosRadius);
            if(hairBones[i].parentIndex != -1) {
                Gizmos.DrawLine(hairBones[i].sourceTransform.position, hairBones[hairBones[i].parentIndex].sourceTransform.position);
            }
        }
    }
}
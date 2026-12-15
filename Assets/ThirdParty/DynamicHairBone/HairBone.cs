using UnityEngine;

[System.Serializable]
public class HairBone {

    public Transform sourceTransform;
    public int parentIndex;
    public float boneLength;
    public Vector3 currentPosition;
    public Vector3 previousPosition;
    public Vector3 targetPosition;
    public Vector3 initialLocalDirection;
    public Quaternion initialRotation;

    public HairBone(Transform sourceTransform, float boneLength, int parentIndex) {
        this.sourceTransform = sourceTransform;
        this.boneLength = boneLength;
        this.parentIndex = parentIndex;
        currentPosition = sourceTransform.position;
        previousPosition = sourceTransform.position;
        targetPosition = sourceTransform.position;
        initialRotation = sourceTransform.rotation;
    }
}
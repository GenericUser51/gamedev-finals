using UnityEngine;

/// <summary>
/// Added by PlayerBodyAnimator to each spawned body model: Unity only sends OnAnimatorIK to the Animator's own
/// GameObject, so this passes it back to the player.
/// </summary>
[RequireComponent(typeof(Animator))]
public class PlayerBodyIKRelay : MonoBehaviour
{
    public PlayerBodyAnimator Owner;
    Animator anim;

    void Awake() => anim = GetComponent<Animator>();

    void OnAnimatorIK(int layerIndex)
    {
        if (Owner != null) Owner.ApplyIK(anim);
    }
}

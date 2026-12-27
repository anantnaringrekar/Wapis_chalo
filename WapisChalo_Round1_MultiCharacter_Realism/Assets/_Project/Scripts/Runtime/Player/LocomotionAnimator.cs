using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class LocomotionAnimator : MonoBehaviour
{
    // Set by CharacterActor while a seated/posed animation owns the Animator.
    public bool ExternalControl;
    public List<string> extraStates = new List<string>(); // filled by the setup menu
    Animator anim;
    CharacterController body;
    float standHeight, airTime, extraTime;
    int next;
    string current = "Move";

    void Awake()
    {
        anim = GetComponent<Animator>();
        body = GetComponentInParent<CharacterController>();
        if (body) standHeight = body.height;
    }

    void Update()
    {
        if (ExternalControl) return;
        if (!body || !anim || !anim.runtimeAnimatorController) return;
        Vector3 v = body.enabled ? body.velocity : Vector3.zero;
        float up = v.y;
        v.y = 0f;
        float speed = v.magnitude;
        anim.SetFloat("Speed", speed, 0.1f, Time.deltaTime);

        float side = 0f;
        if (speed > 0.1f) side = transform.InverseTransformDirection(v).x < -0.3f ? -1f : 1f;
        anim.SetFloat("Side", side, 0.1f, Time.deltaTime);

        airTime = body.enabled && !body.isGrounded ? airTime + Time.deltaTime : 0f;

        // T plays the next extra animation
        if (body.enabled && Keyboard.current != null && Keyboard.current.tKey.wasPressedThisFrame && extraStates.Count > 0)
        {
            string s = extraStates[next++ % extraStates.Count];
            current = s;
            anim.CrossFadeInFixedTime(s, 0.2f, 0, 0f);
            extraTime = 2.5f;
            Debug.Log("Animation: " + s);
            return;
        }

        extraTime -= Time.deltaTime;
        if (extraTime > 0f && speed < 0.1f) return;
        extraTime = 0f;

        if (airTime > 0.2f) Play(up > 0.5f ? "Jump" : "Fall");
        else if (body.height < standHeight - 0.15f) Play("Crouch");
        else Play("Move");
    }

    void Play(string state)
    {
        if (current == state || !anim.HasState(0, Animator.StringToHash(state))) return;
        current = state;
        anim.CrossFadeInFixedTime(state, 0.2f);
    }
}

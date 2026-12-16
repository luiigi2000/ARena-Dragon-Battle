using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR.Hands;
using System.Collections.Generic;

/// <summary>
/// Hand-tracking input for the glasses. Right-hand pinch casts the selected spell (like the mouse),
/// left-hand pinch holds the shield up. In the editor, hold Q to hold the shield up.
/// Put it on the same object as StaffController.
///
/// The left hand is read two ways so the shield still comes up if one doesn't work on the glasses:
/// the finger distance (same as the right hand, with a little more slack), and any pinch/select
/// button the glasses report for the left hand.
/// </summary>
public class HandGestureSpellInput : MonoBehaviour
{
    [Header("References")]
    public StaffController staff;
    [Tooltip("Found or added automatically if empty.")]
    public ForceFieldSpell shieldSpell;

    [Header("Pinch Detection")]
    [Tooltip("Thumb tip to index tip distance (m) that counts as a pinch.")]
    public float pinchOnDistance = 0.03f;
    [Tooltip("Distance (m) the fingers must open to before the pinch is let go.")]
    public float pinchOffDistance = 0.05f;
    [Tooltip("The left hand gets more slack (m), in case it is tracked less tightly.")]
    public float leftHandPinchOn = 0.045f;
    public float leftHandPinchOff = 0.065f;

    private XRHandSubsystem handSubsystem;

    private bool rightPinching;
    private bool leftPinching;
    private bool previousShieldHeld;

    private float leftDistance = -1f;
    private float rightDistance = -1f;

    private static readonly List<XRHandSubsystem> subsystems = new List<XRHandSubsystem>();

    void Start()
    {
        if (staff == null)
            staff = GetComponent<StaffController>();

        FindShieldSpell();
        FindHandSubsystem();
    }

    // The shield spell might be on another object, or missing from the scene that's built to the glasses.
    void FindShieldSpell()
    {
        if (shieldSpell == null)
            shieldSpell = GetComponent<ForceFieldSpell>();

        if (shieldSpell == null)
            shieldSpell = FindAnyObjectByType<ForceFieldSpell>();

        if (shieldSpell == null && staff != null)
        {
            shieldSpell = staff.gameObject.AddComponent<ForceFieldSpell>();
            shieldSpell.spellName = "Force Field";
            Debug.LogWarning("[Hands] No ForceFieldSpell in the scene, so one was added for the left-hand shield.", this);
        }

        // Use the dragon fire's glow material if the shield has none: it is known to show on the glasses.
        if (shieldSpell != null && shieldSpell.shieldMaterial == null)
        {
            FireBreathFx fire = FindAnyObjectByType<FireBreathFx>();
            if (fire != null)
                shieldSpell.shieldMaterial = fire.additiveMaterial;
        }
    }

    void Update()
    {
        if (staff == null)
            return;

        if (shieldSpell == null)
            FindShieldSpell();

        if (handSubsystem == null || !handSubsystem.running)
            FindHandSubsystem();

        bool rightHeld = false;
        bool leftHeld = false;

        if (handSubsystem != null && handSubsystem.running)
        {
            rightHeld = GetPinch(handSubsystem.rightHand, pinchOnDistance, pinchOffDistance, ref rightPinching, out rightDistance) && rightPinching;
            leftHeld = GetPinch(handSubsystem.leftHand, leftHandPinchOn, leftHandPinchOff, ref leftPinching, out leftDistance) && leftPinching;
        }
        else
        {
            rightPinching = leftPinching = false;
            rightDistance = leftDistance = -1f;
        }

        // Right hand controls the selected spell.
        staff.SetCastHeld(rightHeld);

        // Left hand (finger distance, or a pinch/select button the glasses report), or Q in the editor.
        bool leftButton = LeftHandButtonPressed();
        Keyboard keyboard = Keyboard.current;
        bool shieldHeld = leftHeld || leftButton || (keyboard != null && keyboard.qKey.isPressed);

        if (shieldSpell != null)
        {
            if (shieldHeld && !previousShieldHeld)
                shieldSpell.OnCastPressed();

            if (shieldHeld)
                shieldSpell.OnCastHeld(Time.deltaTime);

            if (!shieldHeld && previousShieldHeld)
                shieldSpell.OnCastReleased();
        }

        previousShieldHeld = shieldHeld;
    }

    // Any pinch/select control the glasses' left-hand device has (XR Interaction Toolkit hand input).
    bool LeftHandButtonPressed()
    {
        foreach (InputDevice device in InputSystem.devices)
        {
            if (!device.added || !IsLeftHand(device))
                continue;

            foreach (InputControl control in device.allControls)
            {
                string name = control.name.ToLowerInvariant();
                if (!(name.Contains("pinch") || name.Contains("select")) || name.Contains("ready") || name.Contains("touch"))
                    continue;

                bool down = control is ButtonControl button ? button.isPressed
                          : control is AxisControl axis && axis.ReadValue() > 0.75f;
                if (down)
                    return true;
            }
        }

        return false;
    }

    static bool IsLeftHand(InputDevice device)
    {
        foreach (var usage in device.usages)
            if (usage == UnityEngine.InputSystem.CommonUsages.LeftHand)
                return true;
        return false;
    }

    // Picks the hand tracker that is actually running (there can be more than one, e.g. a simulator).
    void FindHandSubsystem()
    {
        subsystems.Clear();
        SubsystemManager.GetSubsystems(subsystems);

        handSubsystem = null;

        foreach (XRHandSubsystem subsystem in subsystems)
        {
            if (subsystem.running)
            {
                handSubsystem = subsystem;
                return;
            }
        }

        if (subsystems.Count > 0)
            handSubsystem = subsystems[0];
    }

    // Returns true when the hand is tracked. Updates the pinch state with on/off distances so it doesn't flicker.
    static bool GetPinch(XRHand hand, float onDistance, float offDistance, ref bool pinching, out float distance)
    {
        distance = -1f;

        if (!hand.isTracked ||
            !hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out Pose thumbPose) ||
            !hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose indexPose))
        {
            pinching = false;
            return false;
        }

        distance = Vector3.Distance(thumbPose.position, indexPose.position);

        if (!pinching && distance < onDistance)
            pinching = true;
        else if (pinching && distance > offDistance)
            pinching = false;

        return true;
    }

    void OnDisable()
    {
        if (staff != null)
            staff.SetCastHeld(false);

        if (shieldSpell != null && previousShieldHeld)
            shieldSpell.OnCastReleased();

        rightPinching = leftPinching = previousShieldHeld = false;
    }
}

using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;
using WezzelNL.XRKit.Runtime.Data;
using CommonUsages = UnityEngine.XR.CommonUsages;
using InputDevice = UnityEngine.XR.InputDevice;

namespace WezzelNL.XRKit.Runtime.Rig.Devices
{
	[AddComponentMenu("WezzelNL/XR/XRController")]
	public class XRController : XRDevice
	{
		[field: SerializeField] public XRHand Hand { get; private set; }
		
		public InputAction PositionAction { get; private set; }
		public InputAction RotationAction { get; private set; }
		public InputAction IsTrackedAction { get; private set; }
		
		public bool SupportsHapticsImpulse { get; private set; }
		public bool SupportsHapticsCurve { get; private set; }
		
		public InputDevice InputDevice => inputDevice;
		private InputDevice inputDevice;
		

		protected override void OnEnable()
		{
			base.OnEnable();
			var basePath = $"<XRController>{{{Hand.ToString()}}}";
			PositionAction = new("ControllerPosition", InputActionType.Value, $"{basePath}/devicePosition");
			RotationAction = new("ControllerRotation", InputActionType.Value, $"{basePath}/deviceRotation");
			IsTrackedAction = new("IsTracked", InputActionType.Value, $"{basePath}/isTracked");
			PositionAction.performed += OnPositionTracked;
			PositionAction.canceled += OnPositionTracked;
			RotationAction.performed += OnRotationTracked;
			RotationAction.canceled += OnRotationTracked;
			IsTrackedAction.performed += OnTrackingStateChange;
			IsTrackedAction.canceled += OnTrackingStateChange;
			ConnectInputDevice();
			PositionAction.Enable();
			RotationAction.Enable();
			IsTrackedAction.Enable();
		}

		protected override void OnDisable()
		{
			base.OnDisable();
			PositionAction.Disable();
			RotationAction.Disable();
			IsTrackedAction.Disable();
			PositionAction.performed -= OnPositionTracked;
			PositionAction.canceled -= OnPositionTracked;
			RotationAction.performed -= OnRotationTracked;
			RotationAction.canceled -= OnRotationTracked;
			IsTrackedAction.performed -= OnTrackingStateChange;
			IsTrackedAction.canceled -= OnTrackingStateChange;
			PositionAction.Dispose();
			RotationAction.Dispose();
			IsTrackedAction.Dispose();
			DisconnectInputDevice();
			PositionAction = null;
			RotationAction = null;
			IsTrackedAction = null;
		}

		private void ConnectInputDevice()
		{
			if(!inputDevice.isValid) inputDevice = InputDevices.GetDeviceAtXRNode(Hand switch
			{
				XRHand.LeftHand => XRNode.LeftHand,
				XRHand.RightHand => XRNode.RightHand,
				_ => throw new ArgumentOutOfRangeException()
			});
			if(!inputDevice.isValid)
			{
				Debug.LogWarning("Controller input unavailable, the xr controller device is not supported or unity failed to fetch the device.");
				return;
			}

			SupportsHapticsImpulse = inputDevice.TryGetHapticCapabilities(out var capabilities) && capabilities.supportsImpulse;
		}
		
		private void DisconnectInputDevice()
		{
			inputDevice = default;
			SupportsHapticsCurve = false;
			SupportsHapticsImpulse = false;
		}
		
		private void OnPositionTracked(InputAction.CallbackContext ctx)
		{
			if (ctx.performed)
			{
				transform.localPosition = ctx.ReadValue<Vector3>();
			} else transform.localPosition = Vector3.zero;
		}
		
		private void OnRotationTracked(InputAction.CallbackContext ctx)
		{
			if (ctx.performed)
			{
				transform.localRotation = ctx.ReadValue<Quaternion>();
			} else transform.localRotation = Quaternion.identity;
		}
		
		private void OnTrackingStateChange(InputAction.CallbackContext ctx)
		{
			if (!ctx.performed)
			{
				TrackingState = XRDeviceTrackingState.None;
				return;
			}

			if (ctx.valueType == typeof(float))
			{
				var confidence = ctx.ReadValue<float>();
				TrackingState = confidence switch
				{
					< 0.5f => XRDeviceTrackingState.None,
					>= 0.5f => XRDeviceTrackingState.Position | XRDeviceTrackingState.Rotation,
					_ => throw new ArgumentOutOfRangeException(nameof(confidence), confidence, null)
				};
				return;
			}
			TrackingState = (XRDeviceTrackingState)ctx.ReadValue<int>();
		}
		
		public bool TryRumble(float amplitude, float duration)
		{
			if(!inputDevice.isValid) return false;
			if (!SupportsHapticsImpulse) return false;
			
			inputDevice.SendHapticImpulse(0, Mathf.Clamp01(amplitude), duration);
			return true;
		}
		
		public bool TryPlayHapticCurve(AnimationCurve curve, float duration)
		{
			if (!inputDevice.isValid) return false;
			if (!inputDevice.TryGetHapticCapabilities(out var capabilities) || !capabilities.supportsBuffer) return false;

			var sampleCount = Mathf.Min((int)(duration * capabilities.bufferFrequencyHz), (int)capabilities.bufferMaxSize);
			if (sampleCount <= 0) return false;

			var buffer = new byte[sampleCount];
			for (var i = 0; i < sampleCount; i++) buffer[i] = (byte)(Mathf.Clamp01(curve.Evaluate((float)i / sampleCount)) * 255f);

			return inputDevice.SendHapticBuffer(0, buffer);
		}

		public bool TryEndHaptics()
		{
			if(!inputDevice.isValid) return false;
			if (!SupportsHapticsImpulse && !SupportsHapticsCurve) return false;
			inputDevice.StopHaptics();
			return true;
		}

		public bool TryGetJoystick(out Vector2 value)
		{
			value = default;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.primary2DAxis, out value);
		}

		public bool TryGetJoystickPressed(out bool value)
		{
			value = false;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.primary2DAxisClick, out value);
		}
		
		public bool TryGetJoystickTouched(out bool value)
		{
			value = false;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.primary2DAxisTouch, out value);
		}
		
		public bool TryGetTrigger(out float value)
		{
			value = 0;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.trigger, out value);
		}
		
		public bool TryGetTriggerPressed(out bool value)
		{
			value = false;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.triggerButton, out value);
		}
		
		public bool TryGetGrip(out float value)
		{
			value = 0;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.grip, out value);
		}
		
		public bool TryGetGripPressed(out bool value)
		{
			value = false;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.gripButton, out value);
		}

		/// <summary>
		/// Depends on your headset AND RUNTIME (for some reason....)
		/// For more details see https://docs.unity3d.com/6000.2/Documentation/Manual/xr_input.html
		/// </summary>
		/// <param name="value">If the button is pressed</param>
		/// <returns>If the read was successful or not</returns>
		public bool TryGetPrimaryButtonPressed(out bool value)
		{
			value = false;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.primaryButton, out value);
		}
		
		/// <summary>
		/// Depends on your headset AND RUNTIME (for some reason....)
		/// For more details see https://docs.unity3d.com/6000.2/Documentation/Manual/xr_input.html
		/// </summary>
		/// <param name="value">If the user is touching the button without pressing it</param>
		/// <returns>If the read was successful or not</returns>
		public bool TryGetPrimaryButtonTouched(out bool value)
		{
			value = false;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.primaryTouch, out value);
		}
		
		/// <summary>
		/// Depends on your headset AND RUNTIME (for some reason....)
		/// For more details see https://docs.unity3d.com/6000.2/Documentation/Manual/xr_input.html
		/// </summary>
		/// <param name="value">If the button is pressed</param>
		/// <returns>If the read was successful or not</returns>
		public bool TryGetSecondaryButtonPressed(out bool value)
		{
			value = false;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.secondaryButton, out value);
		}
		
		/// <summary>
		/// Depends on your headset AND RUNTIME (for some reason....)
		/// For more details see https://docs.unity3d.com/6000.2/Documentation/Manual/xr_input.html
		/// </summary>
		/// <param name="value">If the user is touching the button without pressing it</param>
		/// <returns>If the read was successful or not</returns>
		public bool TryGetSecondaryButtonTouched(out bool value)
		{
			value = false;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.secondaryTouch, out value);
		}
		
		public bool TryGetMenuButtonPressed(out bool value)
		{
			value = false;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.menuButton, out value);
		}
		
		public bool TryGetBatteryLevel(out float value)
		{
			value = 0f;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.batteryLevel, out value);
		}
		
		public bool TryGetIsPickedUp(out bool value)
		{
			value = false;
			return inputDevice.isValid && inputDevice.TryGetFeatureValue(CommonUsages.userPresence, out value);
		}
	}
}
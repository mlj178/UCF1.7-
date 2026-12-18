using UnityEngine;

namespace CFAssault;

[RequireComponent(typeof(CharacterController))]
public sealed class CFMapExplorer : MonoBehaviour
{
	public Camera view;

	public Vector3 resetPosition;

	public Vector3[] spawnPositions;

	private int spawnIndex;

	public float walkSpeed = 5.5f;

	public float sprintSpeed = 9f;

	public float mouseSensitivity = 2f;

	public bool flyMode;

	private CharacterController motor;

	private float pitch;

	private float vertical;

	private bool showHelp = true;

	private void Awake()
	{
		motor = GetComponent<CharacterController>();
	}

	private void Start()
	{
		Cursor.lockState = CursorLockMode.Locked;
		Cursor.visible = false;
	}

	private void Update()
	{
		if (Input.GetKeyDown(KeyCode.Escape))
		{
			bool num = Cursor.lockState == CursorLockMode.Locked;
			Cursor.lockState = ((!num) ? CursorLockMode.Locked : CursorLockMode.None);
			Cursor.visible = num;
		}
		if (Input.GetMouseButtonDown(0))
		{
			Cursor.lockState = CursorLockMode.Locked;
			Cursor.visible = false;
		}
		if (Input.GetKeyDown(KeyCode.F1))
		{
			showHelp = !showHelp;
		}
		if (Input.GetKeyDown(KeyCode.F))
		{
			flyMode = !flyMode;
			vertical = 0f;
			motor.enabled = !flyMode;
		}
		if (Input.GetKeyDown(KeyCode.R) || base.transform.position.y < -180f)
		{
			motor.enabled = false;
			base.transform.position = resetPosition;
			motor.enabled = !flyMode;
			vertical = 0f;
		}
		if (Input.GetKeyDown(KeyCode.N) && spawnPositions != null && spawnPositions.Length != 0)
		{
			spawnIndex = (spawnIndex + 1) % spawnPositions.Length;
			motor.enabled = false;
			base.transform.position = spawnPositions[spawnIndex];
			resetPosition = base.transform.position;
			motor.enabled = !flyMode;
			vertical = 0f;
		}
		if (Cursor.lockState != CursorLockMode.Locked)
		{
			return;
		}
		base.transform.Rotate(0f, Input.GetAxisRaw("Mouse X") * mouseSensitivity, 0f);
		pitch = Mathf.Clamp(pitch - Input.GetAxisRaw("Mouse Y") * mouseSensitivity, -88f, 88f);
		view.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
		float num2 = (Input.GetKey(KeyCode.LeftShift) ? sprintSpeed : walkSpeed);
		Vector3 direction = Vector3.ClampMagnitude(new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical")), 1f);
		if (flyMode)
		{
			Vector3 vector = view.transform.TransformDirection(direction);
			vector += Vector3.up * ((Input.GetKey(KeyCode.E) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0));
			base.transform.position += vector * num2 * Time.deltaTime * 2f;
			return;
		}
		bool key = Input.GetKey(KeyCode.LeftControl);
		float num3 = (key ? 1.15f : 1.85f);
		if (!key && motor.height < 1.8f && Physics.CheckSphere(base.transform.position + Vector3.up * 1.6f, 0.27f, -5, QueryTriggerInteraction.Ignore))
		{
			num3 = 1.15f;
		}
		motor.height = num3;
		motor.center = Vector3.up * (num3 * 0.5f);
		view.transform.localPosition = Vector3.up * (num3 - 0.17f);
		if (CFSourceLadder.Contains(base.transform.position + Vector3.up * 0.9f) && !Input.GetKey(KeyCode.Space))
		{
			vertical = 0f;
			motor.Move((Vector3.up * direction.z * 3f + base.transform.right * direction.x * 2f) * Time.deltaTime);
			return;
		}
		if (motor.isGrounded && vertical < 0f)
		{
			vertical = -2f;
		}
		if (motor.isGrounded && Input.GetKeyDown(KeyCode.Space))
		{
			vertical = Mathf.Sqrt(45.08f);
		}
		vertical -= 19.6f * Time.deltaTime;
		motor.Move((base.transform.TransformDirection(direction) * (key ? (num2 * 0.5f) : num2) + Vector3.up * vertical) * Time.deltaTime);
	}

	private void OnGUI()
	{
		if (showHelp)
		{
			GUI.Box(new Rect(12f, 12f, 520f, 62f), "CROSSFIRE MAP EXPLORER\nWASD + Mouse | Shift: sprint | Space: jump | Ctrl: crouch\nW/S: climb ladder | F: walk/fly | Q/E: fly down/up | R: reset | N: next spawn | Esc: cursor | F1: hide");
			GUI.Label(new Rect(18f, 78f, 300f, 24f), flyMode ? "FLY MODE" : "WALK MODE");
		}
	}

	private void OnDisable()
	{
		Cursor.lockState = CursorLockMode.None;
		Cursor.visible = true;
	}
}

using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CFBots;

public static class CFMenuNumberInput
{
	public static InputField Create(string name, Transform parent, Vector2 position, Vector2 size, UnityAction<string> commit)
	{
		Image image = CFGameUI.Image(name, parent, position, size, new Color(0.035f, 0.04f, 0.045f));
		image.raycastTarget = true;
		InputField inputField = image.gameObject.AddComponent<InputField>();
		inputField.targetGraphic = image;
		Text text = CFGameUI.Text("Value", image.transform, "", Vector2.zero, size - new Vector2(12f, 4f), 20);
		text.color = new Color32(240, 211, 153, byte.MaxValue);
		text.supportRichText = false;
		inputField.textComponent = text;
		inputField.contentType = InputField.ContentType.IntegerNumber;
		inputField.characterLimit = 3;
		inputField.lineType = InputField.LineType.SingleLine;
		inputField.caretColor = Color.white;
		inputField.customCaretColor = true;
		inputField.selectionColor = new Color(0.55f, 0.42f, 0.19f, 0.7f);
		inputField.onEndEdit.AddListener(commit);
		return inputField;
	}
}

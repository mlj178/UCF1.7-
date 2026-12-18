using System;

namespace CFPorter;

[Serializable]
public class CFViewBundle
{
	public bool hasContent;

	public string view;

	public CFModelPartSpec primaryModel;

	public CFModelPartSpec[] variantModels;

	public CFModelPartSpec[] secondaryModels;

	public CFSocketAttachment[] socketAttachments;

	public CFFxBinding[] fxBindings;

	public CFCameraSpec camera;
}

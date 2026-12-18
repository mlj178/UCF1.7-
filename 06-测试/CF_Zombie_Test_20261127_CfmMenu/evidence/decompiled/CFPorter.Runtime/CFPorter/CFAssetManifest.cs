using System;

namespace CFPorter;

[Serializable]
public class CFAssetManifest
{
	public string schemaVersion = "1.0";

	public string assetId;

	public string category;

	public int index;

	public string codeName;

	public string displayName;

	public bool isVip;

	public bool isBoss;

	public CFViewBundle view1P;

	public CFViewBundle view3P;

	public CFFxGroupSpec[] fxGroups;
}

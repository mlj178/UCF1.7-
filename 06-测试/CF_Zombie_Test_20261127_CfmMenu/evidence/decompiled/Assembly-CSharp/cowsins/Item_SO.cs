using System;
using UnityEngine;

namespace cowsins;

[Serializable]
public class Item_SO : ScriptableObject
{
	[Tooltip("Your item name. Ex: Glock")]
	public string _name;

	[Tooltip("You can describe your item here. Inventory Add-On will show this description on hovering slots in the inventory.")]
	public string description;

	[Tooltip("Custom image of your item")]
	public Sprite icon;

	[Tooltip("Visuals that will appear on a dropped item.")]
	public GameObject pickUpGraphics;

	[Range(1f, 99f)]
	public int maxStack = 1;

	public Vector2Int itemSize = new Vector2Int(1, 1);

	public Sprite irregularItemIcon;

	[Tooltip("Velocity will be decreased depending on the weight of the weapon if this is true.")]
	public bool applyWeight;

	[Range(0.2f, 1f)]
	[Tooltip("Represents the weight of an entire stack of this item.")]
	public float weightMultiplier = 1f;
}

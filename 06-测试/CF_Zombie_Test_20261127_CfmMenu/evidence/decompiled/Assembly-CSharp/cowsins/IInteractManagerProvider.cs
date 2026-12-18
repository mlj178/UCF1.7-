namespace cowsins;

public interface IInteractManagerProvider
{
	float ProgressElapsed { get; }

	bool Inspecting { get; }

	Interactable HighlightedInteractable { get; }

	bool DuplicateWeaponAddsBullets { get; }
}

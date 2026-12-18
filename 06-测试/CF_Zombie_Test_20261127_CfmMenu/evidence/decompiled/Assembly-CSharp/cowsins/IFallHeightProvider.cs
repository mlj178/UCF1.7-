namespace cowsins;

public interface IFallHeightProvider
{
	float? CurrentFallHeight { get; }

	void SetFallHeight(float newFallHeight);
}

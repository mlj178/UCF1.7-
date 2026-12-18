namespace cowsins;

public interface IWeaponRecoilProvider
{
	float RecoilPitchOffset { get; }

	float RecoilYawOffset { get; }

	bool IsRecoilRecovering { get; }

	float RecoilRecoverySpeed { get; }
}

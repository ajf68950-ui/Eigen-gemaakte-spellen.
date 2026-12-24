using UnrealBuildTool;

public class FrontlineForgeTarget : TargetRules
{
	public FrontlineForgeTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Game;
		DefaultBuildSettings = BuildSettingsVersion.Latest;
		IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
		ExtraModuleNames.Add("FrontlineForge");
	}
}

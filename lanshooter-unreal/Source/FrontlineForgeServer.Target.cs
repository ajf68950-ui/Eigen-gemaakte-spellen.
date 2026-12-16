using UnrealBuildTool;

// Dedicated server (Linux voor Docker op ZimaOS, of Windows).
// LET OP: een Server-target bouwen kan alleen met de Unreal Engine uit de
// broncode (GitHub), niet met de versie uit de Epic Games Launcher. Zie README.
public class FrontlineForgeServerTarget : TargetRules
{
	public FrontlineForgeServerTarget(TargetInfo Target) : base(Target)
	{
		Type = TargetType.Server;
		DefaultBuildSettings = BuildSettingsVersion.Latest;
		IncludeOrderVersion = EngineIncludeOrderVersion.Latest;
		ExtraModuleNames.Add("FrontlineForge");
	}
}

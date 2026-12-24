using UnrealBuildTool;

public class FrontlineForge : ModuleRules
{
	public FrontlineForge(ReadOnlyTargetRules Target) : base(Target)
	{
		PCHUsage = PCHUsageMode.UseExplicitOrSharedPCHs;
		PublicDependencyModuleNames.AddRange(new string[] {
			"Core", "CoreUObject", "Engine", "InputCore", "NetCore"
		});
		PrivateDependencyModuleNames.AddRange(new string[] {
			"Slate", "SlateCore", "UMG"
		});
	}
}

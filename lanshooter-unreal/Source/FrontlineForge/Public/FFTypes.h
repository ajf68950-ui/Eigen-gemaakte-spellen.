#pragma once

#include "CoreMinimal.h"
#include "FFTypes.generated.h"

/** Team 0 = toeschouwer, 1 = Team 1, 2 = Team 2. */
namespace FFTeam
{
	constexpr uint8 Spectator = 0;
	constexpr uint8 One = 1;
	constexpr uint8 Two = 2;
}

/** Uiterlijk uit de karaktermaker. Gaat via de PlayerState naar iedereen. */
USTRUCT(BlueprintType)
struct FFFCharacterLook
{
	GENERATED_BODY()

	UPROPERTY(BlueprintReadWrite) uint8 Skin = 2;        // index in SkinColors
	UPROPERTY(BlueprintReadWrite) uint8 Camo = 0;        // index in CamoSets
	UPROPERTY(BlueprintReadWrite) uint8 Headgear = 3;    // 0 niets, 1 pet, 2 helm, 3 helm met net
	UPROPERTY(BlueprintReadWrite) bool bVest = true;
	UPROPERTY(BlueprintReadWrite) bool bGloves = true;
	UPROPERTY(BlueprintReadWrite) bool bKneepads = false;
	UPROPERTY(BlueprintReadWrite) uint8 Build = 1;       // 0 slank, 1 normaal, 2 breed

	static const TArray<FLinearColor>& SkinColors();
	/** Per camo-set: [jas, broek, vest/helm]. */
	static const TArray<TArray<FLinearColor>>& CamoSets();
	static const TArray<FText>& CamoNames();
	static const TArray<FText>& HeadgearNames();
	static const TArray<FText>& BuildNames();
	void Sanitize();
};

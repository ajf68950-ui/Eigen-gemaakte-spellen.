#pragma once

#include "CoreMinimal.h"
#include "GameFramework/HUD.h"
#include "FFHUD.generated.h"

/**
 * In-game HUD, getekend met Canvas (goedkoop, geen assets nodig):
 * richtkruis, leven, munitie, hitmarker, killfeed, teamscores + tijd,
 * scorebord (Tab / Select), toeschouwer-info en rondewinnaar.
 */
UCLASS()
class FRONTLINEFORGE_API AFFHUD : public AHUD
{
	GENERATED_BODY()

public:
	virtual void DrawHUD() override;

private:
	// Overdrive (FFOverdriveHUD.cpp)
	void DrawOverdrive(class AFFPlayerController* PC, class AFFOverdriveState* GS);
	void DrawArenaStatus(class AFFCharacter* C);
	void DrawArenaBoard(class AFFOverdriveState* GS);
	void DrawCrosshair(class AFFCharacter* C);
	void DrawStatus(class AFFCharacter* C);
	void DrawTop(class AFFGameState* GS);
	void DrawKillFeed(class AFFGameState* GS);
	void DrawScoreboard(class AFFGameState* GS);
	void Txt(const FString& Text, float X, float Y, const FLinearColor& Color, float Scale = 1.f, bool bCenter = false);
	float S = 1.f;  // schaal t.o.v. 1080p
};

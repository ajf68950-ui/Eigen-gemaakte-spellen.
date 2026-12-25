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
	// Redding, Vlaggenroof, Zones en Laatste Team (FFGoalHUD.cpp)
	void DrawGoals(class AFFPlayerController* PC, class AFFGoalState* GS);
	void DrawRescue(class AFFPlayerController* PC, class AFFGoalState* GS, uint8 Mine);
	void DrawFlags(class AFFPlayerController* PC, class AFFGoalState* GS, uint8 Mine);
	void DrawZones(class AFFPlayerController* PC, class AFFGoalState* GS);
	void DrawLastTeam(class AFFGoalState* GS);
	void Pointer(class AFFPlayerController* PC, const FVector& World, const FString& Title, const FLinearColor& Color);
	void Bar(const FString& Text, float Part);
	void Task(const FString& Text);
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

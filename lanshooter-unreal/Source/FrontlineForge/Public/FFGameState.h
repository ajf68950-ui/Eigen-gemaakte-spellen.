#pragma once

#include "CoreMinimal.h"
#include "GameFramework/GameStateBase.h"
#include "FFGameState.generated.h"

class AFFMapBuilder;

USTRUCT()
struct FFFKillEvent
{
	GENERATED_BODY()
	UPROPERTY() FString Killer;
	UPROPERTY() FString Victim;
	UPROPERTY() FName Weapon;
	UPROPERTY() bool bHeadshot = false;
	UPROPERTY() uint8 KillerTeam = 0;
	UPROPERTY() uint8 VictimTeam = 0;
};

/** Gedeelde matchstatus: teamnamen, teamscores, rondetijd en killfeed. */
UCLASS()
class FRONTLINEFORGE_API AFFGameState : public AGameStateBase
{
	GENERATED_BODY()

public:
	AFFGameState();
	virtual void BeginPlay() override;
	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const override;

	UPROPERTY(Replicated) FString Team1Name = TEXT("Team 1");
	UPROPERTY(Replicated) FString Team2Name = TEXT("Team 2");
	UPROPERTY(Replicated) int32 Team1Score = 0;
	UPROPERTY(Replicated) int32 Team2Score = 0;
	UPROPERTY(Replicated) int32 ScoreLimit = 50;
	UPROPERTY(Replicated) float RoundEndsAt = 0.f;      // servertijd
	UPROPERTY(Replicated) uint8 WinnerTeam = 0;         // 0 = nog bezig, 3 = gelijkspel
	UPROPERTY(Replicated) FName MapName = "dagbesteding";
	/** true zolang een teamnaam nog standaard is: dan mag een speler hem kiezen. */
	UPROPERTY(Replicated) bool bTeam1NameLocked = false;
	UPROPERTY(Replicated) bool bTeam2NameLocked = false;

	FString GetTeamName(uint8 Team) const;
	float GetRemainingTime() const;

	UFUNCTION(NetMulticast, Reliable)
	void MulticastKill(const FFFKillEvent& Event);

	/** Laatste kills voor de HUD (lokaal bijgehouden). */
	TArray<TPair<double, FFFKillEvent>> KillFeed;

private:
	UPROPERTY() TObjectPtr<AFFMapBuilder> Map;
};

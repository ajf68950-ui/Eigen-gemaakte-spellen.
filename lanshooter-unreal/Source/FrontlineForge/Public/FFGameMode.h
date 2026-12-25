#pragma once

#include "CoreMinimal.h"
#include "GameFramework/GameModeBase.h"
#include "FFGameMode.generated.h"

class AFFPlayerController;

/**
 * Regels van een match (alleen op de server):
 *  - iedereen begint als toeschouwer, kiest dan team (max 12 per team) en wapen
 *  - teamscore = kills; eerste aan ScoreLimit of hoogste na de tijd wint
 *  - respawn na RespawnDelay seconden op een vrije plek van het eigen team
 *  - teamnamen: standaard "Team 1"/"Team 2"; een speler mag een naam kiezen
 *    zolang die nog standaard is, de admin kan altijd een naam toewijzen.
 * Instellen via env-variabelen (Docker) of de opdrachtregel, zie README.
 */
UCLASS(Config = Game)
class FRONTLINEFORGE_API AFFGameMode : public AGameModeBase
{
	GENERATED_BODY()

public:
	AFFGameMode();
	virtual void InitGame(const FString& MapName, const FString& Options, FString& ErrorMessage) override;
	virtual void BeginPlay() override;
	virtual void PostLogin(APlayerController* NewPlayer) override;
	virtual void Logout(AController* Exiting) override;
	virtual AActor* ChoosePlayerStart_Implementation(AController* Player) override;

	UPROPERTY(Config) int32 MaxPerTeam = 12;
	UPROPERTY(Config) float RespawnDelay = 5.f;
	UPROPERTY(Config) int32 ScoreLimit = 50;           // GOK
	UPROPERTY(Config) float RoundMinutes = 15.f;       // GOK

	virtual void RequestTeam(AFFPlayerController* PC, uint8 Team);
	virtual void RequestLoadout(AFFPlayerController* PC, FName Weapon);
	bool SetTeamName(uint8 Team, const FString& Name, bool bAdmin);
	void OnPlayerKilled(AController* Victim, AController* Killer, FName Weapon, bool bHeadshot);
	/** Admin-opdracht; geeft een antwoord voor in de chat/console terug. */
	FString HandleAdmin(AFFPlayerController* PC, const FString& Password, const FString& Command);

	int32 CountTeam(uint8 Team, const AController* Except = nullptr) const;

protected:
	virtual void SpawnPlayer(AController* C);
	virtual void RespawnLater(AController* C);
	/** Tellen uitgeschakelde tegenstanders mee voor de teamscore? */
	virtual bool KillsScore() const { return true; }
	virtual void StartRound();
	void EndRound(uint8 Winner);
	virtual void CheckRoundTimer();
	FTransform PickSpawn(uint8 Team);

	FString AdminPassword;
	TMap<uint8, int32> NextSpawn;
	FTimerHandle RoundTimer;
};

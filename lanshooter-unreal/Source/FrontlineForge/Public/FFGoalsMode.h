#pragma once

#include "CoreMinimal.h"
#include "FFGameMode.h"
#include "FFGoal.h"
#include "FFGoals.h"
#include "FFNavGrid.h"
#include "UObject/ObjectKey.h"
#include "FFGoalsMode.generated.h"

class AFFBotController;
class AFFCharacter;
class AFFGoalState;

/** Wat een bot onthoudt. */
struct FFGoalBrain
{
	TWeakObjectPtr<AFFCharacter> Body;      // nieuw lijf = opnieuw beginnen
	TWeakObjectPtr<AFFCharacter> Enemy;
	TArray<FVector> Path;
	int32 At = 0;
	FVector Target = FVector::ZeroVector;
	FVector Last = FVector::ZeroVector;
	FRotator View = FRotator::ZeroRotator;
	double Until = 0.0, NextUrgent = 0.0, NextLook = 0.0, Since = -1.0, NextStrafe = 0.0, NextShot = 0.0;
	float Strafe = 0.f, Stuck = 0.f;
	bool bBusy = false;                      // onderweg voor het doel zelf
	bool bHunt = false;                      // achter de drager van de eigen vlag aan
};

/**
 * Redding, Vlaggenroof, Zones en Laatste Team (alleen op de server). Teams,
 * wapens en spawns komen uit AFFGameMode; hier komen de doelen en bots bij.
 * Eigen plekken in een level: Target Points met Actor Tags, zie README.
 */
UCLASS()
class FRONTLINEFORGE_API AFFGoalsMode : public AFFGameMode
{
	GENERATED_BODY()

public:
	AFFGoalsMode();
	virtual void InitGame(const FString& MapName, const FString& Options, FString& ErrorMessage) override;
	virtual void InitGameState() override;
	virtual void Tick(float DeltaSeconds) override;
	virtual void RequestTeam(AFFPlayerController* PC, uint8 Team) override;

protected:
	virtual void SpawnPlayer(AController* C) override;
	virtual void StartRound() override;
	virtual void CheckRoundTimer() override;
	virtual void RespawnLater(AController* C) override;
	virtual bool KillsScore() const override { return false; }

private:
	struct FSpot { FVector Pos = FVector::ZeroVector; float Yaw = 0.f; uint8 Pose = 0; };
	struct FBase { FVector Pos = FVector::ZeroVector; float Radius = 300.f; bool bMarked = false; };

	// ---- plekken in de map ----
	void BuildMapData();
	FBase FindBase(uint8 Team) const;
	FVector FlagSpot(const FVector& Spawn, const FVector& Other) const;
	void FindSpots();
	TArray<FVector> FindZones() const;
	FVector OnFloor(const FVector& P) const;
	bool FarFromBases(const FVector& P) const;
	float OpenYaw(const FVector& P) const;
	FCollisionQueryParams MapOnly() const;
	bool Blocked(const FVector& A, const FVector& B) const;

	// ---- doelen ----
	void ResetGoals();
	AFFGoal* AddGoal(EFFGoalKind Kind, const FVector& Pos, uint8 Team);
	int32 LostWanted() const;
	void AddLost();
	int32 Followers(const AFFCharacter* C) const;
	bool CanFind(const AFFCharacter* C, const AFFGoal* G) const;
	void TickRescue(double Now, float Dt);
	void Follow(AFFGoal* G, float Dt);
	void TickFlags(double Now);
	void FlagHome(AFFGoal* G);
	void DropFlag(AFFGoal* G, double Now);
	void TickZones(double Now, float Dt);
	void TickDuel(double Now);
	void StartDuel();
	void EndDuel(uint8 Winner, const FString& Why);
	void RespawnAll();
	void AddPoints(int32 T1, int32 T2);
	void Point(AFFPlayerState* PS);
	void News(const FString& Text, uint8 Team);
	int32 Living(uint8 Team) const;

	// ---- bots ----
	void BalanceBots();
	void AddBot(uint8 Team);
	bool DropBot(uint8 Team);
	void Think(AController* C, AFFCharacter* Me, double Now, float Dt);
	void Aim(AController* C, AFFCharacter* Me, AFFCharacter* Foe, FFGoalBrain& B, double Now, float Dt);
	FVector Route(AFFCharacter* Me, FFGoalBrain& B, double Now);
	void SetRoute(const AFFCharacter* Me, FFGoalBrain& B, const FVector& To, double Until);
	bool Urgent(const AFFCharacter* Me, FVector& Out) const;
	bool Hunts(const AFFCharacter* Me) const;
	FVector Wander(const AFFCharacter* Me) const;
	FVector Around(const FVector& P, float R) const;

	AFFGoalState* State() const;
	static uint8 TeamOf(const AFFCharacter* C);
	static bool IsUp(const AFFCharacter* C);
	bool Is(FName M) const { return Mode == M; }

	UPROPERTY() TArray<TObjectPtr<AFFGoal>> Goals;
	UPROPERTY() TArray<TObjectPtr<AFFBotController>> Bots;
	TMap<TObjectKey<AController>, FFGoalBrain> Brains;
	TSet<TObjectKey<AController>> Out;           // Laatste Team: al uitgeschakeld in deze ronde
	TArray<AFFCharacter*> Alive;                 // geldt alleen binnen een Tick
	TArray<FSpot> Spots;
	TArray<FVector> Area;
	TUniquePtr<FFNavGrid> Grid;
	FBase Bases[2];
	FName Mode;
	int32 BotsWanted = 0;
	int32 BotNr[2] = { 0, 0 };                   // laatst uitgedeelde nummer per team
	int32 WaitFrames = 5;                        // tot de map er echt is
	bool bMapReady = false;
	double NextBalance = 0.0, NextLost = 0.0, NextZonePoint = 0.0;
	double DuelBegan = 0.0, DuelEnds = 0.0;
};

#pragma once

#include "CoreMinimal.h"
#include "CollisionQueryParams.h"
#include "FFGameMode.h"
#include "FFBotController.h"
#include "FFNavGrid.h"
#include "FFOverdriveMode.generated.h"

class AFFArenaItem;
class AFFArenaRocket;
class AFFCharacter;
class AFFPlayerState;

/**
 * Overdrive (alleen op de server): ieder voor zich, wapens en powerups oppakken.
 * Starten met ?game=/Script/FrontlineForge.FFOverdriveMode?Bots=7 achter de mapnaam,
 * of LANSHOOTER_MODE=overdrive. De teammodus (AFFGameMode) blijft ongewijzigd.
 */
UCLASS()
class FRONTLINEFORGE_API AFFOverdriveMode : public AFFGameMode
{
	GENERATED_BODY()

public:
	AFFOverdriveMode();
	virtual void InitGame(const FString& MapName, const FString& Options, FString& ErrorMessage) override;
	virtual void PostLogin(APlayerController* NewPlayer) override;
	virtual void Logout(AController* Exiting) override;
	virtual void Tick(float DeltaSeconds) override;

	virtual void RequestTeam(AFFPlayerController* PC, uint8 Team) override;
	virtual void RequestLoadout(AFFPlayerController* PC, FName Weapon) override;

	// ---- voor UFFArena, raketten en bots ----
	void Shoot(AFFCharacter* Me, FName Weapon, FVector Start, FRotator Rot, bool bAim);
	bool SwitchWeapon(AFFCharacter* Me, FName Weapon);
	void StepRocket(AFFArenaRocket* R, float Dt);
	/** Zit er een muur tussen deze twee punten? */
	bool Blocked(const FVector& A, const FVector& B) const;
	const FFNavGrid* Nav() const { return Grid.Get(); }
	const TArray<TObjectPtr<AFFArenaItem>>& GetItems() const { return Items; }

protected:
	virtual void SpawnPlayer(AController* C) override;
	virtual void StartRound() override;
	virtual void CheckRoundTimer() override {}

private:
	/** Wat de server per deelnemer bijhoudt, ook als hij even uitgeschakeld is. */
	struct FFighter
	{
		TWeakObjectPtr<AController> C;
		double RespawnAt = 0.0;
		double LastFrag = -99.0;
		int32 Streak = 0;
		int32 Multi = 0;
		bool bAuto = false;      // bot, of de zelftest
		FFBotBrain Brain;
	};
	FFighter* Find(const AController* C);
	FFighter& FindOrAdd(AController* C);
	int32 Playing() const;
	void AddBot();
	bool DropBot();

	void BuildMapData();
	TArray<FVector> OpenSpots(int32 Every) const;
	static TArray<FVector> Spread(const TArray<FVector>& From, int32 Count, double MinDist);
	AFFArenaItem* AddItem(FName Kind, const FVector& At);
	void ResetItem(AFFArenaItem* I);
	void TickItems(double Now);
	bool Take(AFFCharacter* C, AFFArenaItem* I);
	void Drop(AFFCharacter* C);
	void TickStatus(AFFCharacter* C, double Now, float Dt);

	void Explode(AFFArenaRocket* R, AFFCharacter* Direct, const FVector& Dir);
	void Damage(AFFCharacter* V, AController* Attacker, float Amount, bool bHead, FName Weapon, bool bTriple);
	void Kill(AFFCharacter* V, AController* Killer, FName Weapon, bool bHead);
	void Medals(FFighter& K, const FString& Victim);
	void CheckScore();
	void TimeUp();
	void FinishRound();
	void Tell(AController* C, const FString& Text, FName Kind, FName Item = NAME_None);
	void TellAll(const FString& Text, FName Kind, FName Item = NAME_None);
	class AFFOverdriveState* State() const;
	FCollisionQueryParams MapOnly() const;

	TArray<TUniquePtr<FFighter>> Fighters;
	UPROPERTY() TArray<TObjectPtr<AFFArenaItem>> Items;
	TUniquePtr<FFNavGrid> Grid;
	TArray<FVector> SpawnSpots;
	TWeakObjectPtr<AController> Leader;
	int32 BotsWanted = 0;
	int32 WaitFrames = 5;        // tot de map er echt is
	bool bMapReady = false;
	bool bFirstFrag = false;
	bool bOneToGo = false;
};

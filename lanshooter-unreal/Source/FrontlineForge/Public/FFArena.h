#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "Engine/NetSerialization.h"
#include "FFOverdrive.h"
#include "FFArena.generated.h"

class AFFCharacter;
class UInputComponent;

/**
 * Alles wat een speler in Overdrive extra heeft: pantser, wapens met munitie en
 * powerups. Zit aan elke AFFCharacter, maar doet niets in de teammodus.
 */
UCLASS()
class FRONTLINEFORGE_API UFFArena : public UActorComponent
{
	GENERATED_BODY()

public:
	UFFArena();
	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const override;
	virtual void TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction) override;

	/** Is de spelmodus Overdrive? */
	bool IsOn() const;
	AFFCharacter* Char() const;

	// ---- voor de eigen speler ----
	void BindKeys(UInputComponent* PIC);
	/** Schieten als het mag; het vasthouden van de knop regelt AFFCharacter. */
	void TryFire();
	void Next() { Cycle(1); }
	void Prev() { Cycle(-1); }

	// ---- voor de HUD ----
	UPROPERTY(Replicated) int32 Armor = 0;
	/** Munitie per wapen (volgorde FFOD::WeaponOrder); -1 = niet in bezit. */
	UPROPERTY(Replicated) TArray<int32> Ammo;
	/** Tot welke servertijd elke powerup werkt. */
	UPROPERTY(Replicated) TArray<float> PowerUntil;
	/** Bit per lopende powerup, voor iedereen zichtbaar. */
	UPROPERTY(ReplicatedUsing = OnRep_PowerFlags) uint8 PowerFlags = 0;

	bool Has(int32 Power) const { return (PowerFlags & (1 << Power)) != 0; }
	float PowerLeft(int32 Power) const;
	bool Owns(int32 Index) const { return Ammo.IsValidIndex(Index) && Ammo[Index] >= 0; }

	// ---- server ----
	void ServerReset();
	void SetPowerFlags(uint8 Flags);
	/** Waar stonden de voeten op dit (server)moment? */
	FVector FeetAt(double Time) const;
	double ProtectUntil = 0.0;
	double NextFire = 0.0;
	double NextDecay = 0.0;
	float RegenRest = 0.f;

	UFUNCTION(NetMulticast, Unreliable)
	void MulticastShots(FName Weapon, const TArray<FVector_NetQuantize>& Ends);

private:
	template<int32 N> void Slot() { Pick(N); }
	void Pick(int32 SlotIndex);
	void Cycle(int32 Dir);

	UFUNCTION(Server, Reliable)
	void ServerShoot(FName Weapon, FVector_NetQuantize100 Start, FRotator Rot, bool bAim);
	UFUNCTION(Server, Reliable)
	void ServerSwitch(FName Weapon);
	UFUNCTION()
	void OnRep_PowerFlags();

	double LocalNextFire = 0.0;
	TArray<TPair<double, FVector>> History;
};

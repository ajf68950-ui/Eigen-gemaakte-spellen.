#pragma once

#include "CoreMinimal.h"
#include "FFWeapons.h"

class UStaticMesh;

/**
 * Alle getallen van de spelmodus Overdrive op een plek: ieder voor zich, heel
 * snel bewegen, wapens en powerups oppakken. Zelfde waarden als in de Unity-
 * versie (Core/Modes.cs) en Godot (shared/overdrive_rules.gd), hier in cm.
 * Waarden zijn een eerste GOK en later te balanceren.
 */
struct FFODItem
{
	FName Id;
	FString Name;
	FLinearColor Color;
	float Respawn = 20.f;    // seconden
	int32 Amount = 0;
	bool bWeapon = false;
	int32 Power = -1;        // 0..4 = powerup
	FString Info;
};

/** Bouwsteen van een model: 0 kubus, 1 cilinder, 2 bol, 3 kegel. Maten in cm. */
struct FFODPart
{
	uint8 Shape = 0;
	FVector Loc = FVector::ZeroVector;
	FVector Size = FVector::OneVector;
	FRotator Rot = FRotator::ZeroRotator;
	FName Color;
};

namespace FFOD
{
	constexpr int32 MaxPlayers = 24;
	constexpr int32 FragLimit = 30;
	constexpr float RoundMinutes = 10.f;
	constexpr float RoundPause = 9.f;        // eindstand in beeld
	constexpr float RespawnTime = 1.5f;
	constexpr float SpawnProtection = 1.2f;
	constexpr int32 SoftMax = 100;           // boven 100 loopt leven/pantser langzaam terug
	constexpr int32 HardMax = 200;
	constexpr float ArmorAbsorb = 0.66f;

	// Beweging
	constexpr float Speed = 800.f;
	constexpr float Jump = 660.f;
	constexpr float Gravity = 1900.f;
	constexpr float Friction = 6.f;
	constexpr float GroundAccel = 11.f;
	constexpr float AirAccel = 1.6f;
	constexpr float AirControl = 3.5f;       // rad/s bijsturen in de lucht
	constexpr float MaxSpeed = 1700.f;
	constexpr float SwitchTime = 0.2f;

	// Powerups
	enum EPower { Triple, Turbo, Ghost, Shield, Regen };
	constexpr int32 PowerCount = 5;
	constexpr float PowerTime = 30.f;
	constexpr float PowerFirst = 20.f;
	constexpr float PowerRespawn = 75.f;
	constexpr float TripleMult = 3.f;
	constexpr float ShieldMult = 0.33f;
	constexpr float TurboSpeed = 1.35f;
	constexpr float TurboFire = 1.35f;
	constexpr float RegenPerSec = 12.f;

	// Raketten
	constexpr float RocketSpeed = 2700.f;
	constexpr float SplashRadius = 340.f;
	constexpr float Knockback = 1250.f;
	constexpr float SelfDamage = 0.5f;
	constexpr int32 Pellets = 10;

	constexpr int32 WeaponCount = 6;
	/** Volgorde van de toetsen 1 t/m 6; index 0 is het startwapen (raakt nooit leeg). */
	const TArray<FName>& WeaponOrder();
	int32 WeaponSlot(FName Id);
	FString WeaponShort(FName Id);
	const TArray<FFWeaponDef>& Weapons();

	const TArray<FFODItem>& Items();
	const FFODItem* FindItem(FName Id);
	/** Id van powerup 0..4. */
	FName PowerId(int32 Power);

	FLinearColor PlayerColor(int32 PlayerId);

	/** Vormen van een wapen (loop langs X). OutMuzzle = afstand tot de monding. */
	TArray<FFODPart> GunParts(FName Weapon, float& OutMuzzle);
	/** Vormen van iets om op te pakken. Kleuren: glow, solid, dark, white of een wapenkleur. */
	TArray<FFODPart> ItemParts(FName Item);
}

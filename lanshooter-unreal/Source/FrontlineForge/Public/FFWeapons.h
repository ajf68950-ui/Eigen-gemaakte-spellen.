#pragma once

#include "CoreMinimal.h"

/**
 * Alle wapens van Frontline Forge op een plek (zelfde tabel als de Godot-
 * versie, shared/weapons.gd). Server en client lezen dezelfde waarden.
 * Afstanden hier in METERS; Unreal rekent in cm, dus *100 bij gebruik.
 * Waarden zijn een eerste GOK, later balanceren (100 levenspunten).
 */
struct FFWeaponDef
{
	FName Id;
	FText Name;
	FText Kind;
	FText Info;
	int32 Damage = 30;
	float HeadMult = 2.f;
	float Interval = 0.1f;   // seconden tussen schoten
	bool bAuto = true;
	int32 Mag = 30;
	int32 Reserve = 90;
	float Reload = 2.2f;
	float SpreadHip = 1.6f;  // graden
	float SpreadAim = 0.25f;
	float FalloffStart = 35.f;
	float FalloffEnd = 80.f;
	float FalloffMin = 0.65f;
	float Range = 200.f;
	float ZoomFov = 55.f;
	float Kick = 0.7f;       // graden terugslag omhoog per schot
};

namespace FFWeapons
{
	constexpr float HeadHeight = 142.f;   // cm vanaf de voeten: daarboven = hoofd
	constexpr int32 MaxHealth = 100;

	/** Aan tijdens Overdrive: Get, IsValid en DamageAt gebruiken dan de wapens uit FFOverdrive. */
	extern bool bOverdrive;

	const TArray<FFWeaponDef>& All();
	const FFWeaponDef& Get(FName Id);
	bool IsValid(FName Id);
	FName Default();
	int32 DamageAt(FName Id, float DistMeters, bool bHeadshot);
}

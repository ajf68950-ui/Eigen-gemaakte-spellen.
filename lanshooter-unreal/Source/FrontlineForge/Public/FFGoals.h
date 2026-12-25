#pragma once

#include "CoreMinimal.h"

/**
 * De teammodi met een doel: Redding, Vlaggenroof, Zones en Laatste Team.
 * Zelfde namen en getallen als in Unity (Core/Modes.cs) en Godot
 * (shared/goal_rules.gd), hier in cm. Waarden zijn een eerste GOK.
 */
struct FFModeInfo
{
	FName Id;
	FString Name;
	FString Info;
	int32 Limit = 0;
};

/** Volgorde ligt vast: gaat zo over het netwerk. */
enum class EFFGoalKind : uint8 { Person, Rescue, Flag, Zone };
/** Persoon: verstopt, wordt geholpen, loopt mee, achtergelaten. Vlag: thuis, -, onderweg, op de grond. Zone: rustig, omstreden, verandert. */
enum class EFFGoalState : uint8 { Idle, Finding, Moving, Dropped };

namespace FFGoals
{
	const FName Rescue("redding");
	const FName Flag("vlag");
	const FName Zones("zones");
	const FName LastTeam("laatste");

	/** Modi om tegen bots te spelen, in menuvolgorde (Overdrive als laatste). */
	const TArray<FFModeInfo>& Modes();
	const FFModeInfo* Find(FName Id);
	/** Een van de vier modi die AFFGoalsMode regelt? */
	bool IsGoalMode(FName Id);
	/** Hoeveel mensen er tegelijk vermist zijn. */
	int32 LostCount(int32 Players);
	bool Near(const FVector& A, const FVector& B, float Radius);

	constexpr float RoundMinutes = 10.f;
	// Redding
	constexpr int32 MinLost = 4, MaxLost = 8, MaxFollowers = 2;
	constexpr float FindRadius = 170.f, FindTime = 1.5f;
	constexpr float FollowGap = 130.f, FollowSpeed = 680.f;
	constexpr float NewLostAfter = 8.f, CallEvery = 9.f, CallRange = 2400.f;
	// Vlaggenroof
	constexpr float TouchRadius = 130.f, FlagReturn = 25.f;
	constexpr float FlagFromSpawn = 1200.f;   // zonder markering in de map staat de vlag zo ver lopen van de spawn
	// Zones
	constexpr float ZoneRadius = 400.f, CaptureTime = 6.f, ZonePointEvery = 2.5f;
	constexpr int32 MaxCapturers = 3;
	// Laatste Team
	constexpr float DuelTime = 150.f, DuelPause = 5.f;
	/** Hoogteverschil waarbij je nog bij een doel bent (een verdieping hoger telt niet). */
	constexpr float MaxHeight = 160.f;
}

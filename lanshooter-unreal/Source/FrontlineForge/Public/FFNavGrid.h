#pragma once

#include "CoreMinimal.h"

/**
 * Raster van plekken waar je kunt staan, uitgerekend uit de botsvormen van de
 * geladen map (dus ook voor zelf bewerkte maps). Begint bij een spawnplek en
 * breidt uit zolang er vrije vloer is: alles in het raster is bereikbaar.
 * Verdiepingen boven elkaar kunnen ook. Overdrive en de teammodi met een doel
 * gebruiken dit voor plekken in de map en de routes van bots.
 */
class FRONTLINEFORGE_API FFNavGrid
{
public:
	static constexpr float Cell = 50.f;
	static constexpr float Step = 36.f;

	TArray<FVector> Nodes;       // plek op de vloer
	TArray<uint8> Openness;      // hoeveel van de 8 buurplekken vrij zijn
	TArray<bool> Indoor;         // zit er een plafond boven?

	/** Bouwt het raster vanaf de eerste beginplek die een groot gebied oplevert. */
	static TUniquePtr<FFNavGrid> Build(const UWorld* World, const TArray<FVector>& Seeds);
	int32 Nearest(const FVector& Pos, float MaxDist, int32 MinOpen = 0) const;
	/** Route over de vloer. Leeg als er geen is. */
	TArray<FVector> Path(const FVector& From, const FVector& To) const;
	/** Aantal stappen van deze plek naar elke andere (-1 = niet bereikbaar). */
	TArray<int32> StepsFrom(int32 Start) const;
	/** Plekken waar gespeeld wordt, met MinOpen t/m MaxOpen vrije buurplekken (8 = midden op een open stuk, 3 tot 5 =
	 *  langs een muur of in een hoek). Heeft de map binnenruimtes, dan telt buiten alleen mee vlak bij het gebouw. */
	TArray<int32> Spots(int32 Every, int32 MinOpen = 8, int32 MaxOpen = 8) const;
	/** Vult Out aan tot Count plekken, steeds de plek die het verst van alle andere ligt. */
	static void Spread(const TArray<FVector>& From, int32 Count, double MinDist, TArray<FVector>& Out);

private:
	TMultiMap<FIntPoint, int32> ByCell;      // meer vloeren boven elkaar in een vakje kan
	TArray<TArray<int32, TInlineAllocator<8>>> Links;

	static FIntPoint CellOf(const FVector& P) { return FIntPoint(FMath::RoundToInt32(P.X / Cell), FMath::RoundToInt32(P.Y / Cell)); }
	void Flood(const UWorld* World, const FVector& Seed);
	void TryAdd(const UWorld* World, const FIntPoint& C, float Z, float MaxStep);
	int32 At(const FIntPoint& C, float Z) const;
	void Connect();
};

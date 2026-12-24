#pragma once

#include "CoreMinimal.h"

/**
 * Raster van plekken waar je kunt staan, uitgerekend uit de botsvormen van de
 * geladen map (dus ook voor zelf bewerkte maps). Begint bij een spawnplek en
 * breidt uit zolang er vrije vloer is: alles in het raster is bereikbaar.
 * Overdrive gebruikt dit voor oppakplekken, spawns en de routes van bots.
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
	int32 Nearest(const FVector& Pos, float MaxDist) const;
	/** Route over de vloer. Leeg als er geen is. */
	TArray<FVector> Path(const FVector& From, const FVector& To) const;

private:
	TMap<FIntPoint, int32> ByCell;
	TArray<TArray<int32, TInlineAllocator<8>>> Links;

	static FIntPoint CellOf(const FVector& P) { return FIntPoint(FMath::RoundToInt32(P.X / Cell), FMath::RoundToInt32(P.Y / Cell)); }
	void Flood(const UWorld* World, const FVector& Seed);
	void TryAdd(const UWorld* World, const FIntPoint& C, float Z, float MaxStep);
	int32 At(const FIntPoint& C, float Z) const;
	void Connect();
};

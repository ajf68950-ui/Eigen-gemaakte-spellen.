#include "FFNavGrid.h"
#include "FFCharacter.h"
#include "CollisionQueryParams.h"
#include "CollisionShape.h"
#include "Engine/HitResult.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "Algo/Reverse.h"

static const FIntPoint NavDirs[8] = { {1, 0}, {-1, 0}, {0, 1}, {0, -1}, {1, 1}, {-1, 1}, {1, -1}, {-1, -1} };
static constexpr int32 NavMaxNodes = 40000;
static constexpr float BodyRadius = 34.f, BodyHeight = 180.f;

static FCollisionQueryParams NavQuery(const UWorld* World)
{
	FCollisionQueryParams Q(SCENE_QUERY_STAT(FFNav), false);
	for (TActorIterator<AFFCharacter> It(World); It; ++It) Q.AddIgnoredActor(*It);
	return Q;
}

TUniquePtr<FFNavGrid> FFNavGrid::Build(const UWorld* World, const TArray<FVector>& Seeds)
{
	TUniquePtr<FFNavGrid> Best;
	for (const FVector& S : Seeds)
	{
		if (Best && Best->Nearest(S, 150.f) >= 0) continue;
		TUniquePtr<FFNavGrid> G = MakeUnique<FFNavGrid>();
		G->Flood(World, S);
		if (!Best || G->Nodes.Num() > Best->Nodes.Num()) Best = MoveTemp(G);
		if (Best->Nodes.Num() > 4000) break;
	}
	if (!Best || Best->Nodes.Num() == 0) return nullptr;
	Best->Connect();
	return Best;
}

void FFNavGrid::Flood(const UWorld* World, const FVector& Seed)
{
	TryAdd(World, CellOf(Seed), Seed.Z, 130.f);
	for (int32 i = 0; i < Nodes.Num() && Nodes.Num() < NavMaxNodes; i++)
	{
		const FVector From = Nodes[i];
		for (int32 k = 0; k < 4; k++) TryAdd(World, CellOf(From) + NavDirs[k], From.Z, Step);
	}
}

void FFNavGrid::TryAdd(const UWorld* World, const FIntPoint& C, float Z, float MaxStep)
{
	if (ByCell.Contains(C)) return;
	static const FCollisionShape Body = FCollisionShape::MakeCapsule(BodyRadius, (BodyHeight - Step) * 0.5f);
	const FCollisionQueryParams Q = NavQuery(World);
	const FVector Top(C.X * Cell, C.Y * Cell, Z + MaxStep + 30.f);
	FHitResult Hit;
	if (!World->LineTraceSingleByChannel(Hit, Top, Top - FVector(0, 0, MaxStep * 2.f + 30.f), ECC_Pawn, Q)) return;
	if (Hit.bStartPenetrating || Hit.ImpactNormal.Z < 0.72f) return;
	const FVector P = Hit.ImpactPoint;
	if (World->OverlapBlockingTestByChannel(P + FVector(0, 0, Step + (BodyHeight - Step) * 0.5f), FQuat::Identity, ECC_Pawn, Body, Q)) return;
	ByCell.Add(C, Nodes.Num());
	Nodes.Add(P);
	Indoor.Add(World->LineTraceTestByChannel(P + FVector(0, 0, 150.f), P + FVector(0, 0, 900.f), ECC_Pawn, Q));
}

int32 FFNavGrid::At(const FIntPoint& C, float Z) const
{
	const int32* N = ByCell.Find(C);
	return N && FMath::Abs(Nodes[*N].Z - Z) <= Step + 2.f ? *N : -1;
}

void FFNavGrid::Connect()
{
	Links.SetNum(Nodes.Num());
	Openness.SetNumZeroed(Nodes.Num());
	for (int32 i = 0; i < Nodes.Num(); i++)
	{
		const FIntPoint C = CellOf(Nodes[i]);
		const float Z = Nodes[i].Z;
		for (int32 k = 0; k < 8; k++)
		{
			const FIntPoint D = NavDirs[k];
			const int32 N = At(C + D, Z);
			if (N < 0) continue;
			// Schuin alleen als beide rechte buren vrij zijn: nooit door een hoek
			if (k >= 4 && (At(C + FIntPoint(D.X, 0), Z) < 0 || At(C + FIntPoint(0, D.Y), Z) < 0)) continue;
			Links[i].Add(N);
		}
		Openness[i] = static_cast<uint8>(Links[i].Num());
	}
}

int32 FFNavGrid::Nearest(const FVector& Pos, float MaxDist) const
{
	const FIntPoint C = CellOf(Pos);
	const int32 R = FMath::CeilToInt32(MaxDist / Cell);
	int32 Best = -1;
	double BestD = double(MaxDist) * MaxDist;
	for (int32 X = -R; X <= R; X++)
	{
		for (int32 Y = -R; Y <= R; Y++)
		{
			const int32* N = ByCell.Find(C + FIntPoint(X, Y));
			if (!N) continue;
			FVector D = Nodes[*N] - Pos;
			D.Z *= 0.3;
			if (D.SizeSquared() < BestD) { BestD = D.SizeSquared(); Best = *N; }
		}
	}
	return Best;
}

TArray<FVector> FFNavGrid::Path(const FVector& From, const FVector& To) const
{
	TArray<FVector> Out;
	const int32 A = Nearest(From, 250.f), B = Nearest(To, 250.f);
	if (A < 0 || B < 0) return Out;

	// A* met een hoop; liever door het midden lopen dan langs muren schuren
	struct FOpen { float F; int32 N; bool operator<(const FOpen& O) const { return F < O.F; } };
	TArray<float> Cost;
	TArray<int32> Prev;
	Cost.Init(MAX_flt, Nodes.Num());
	Prev.Init(-1, Nodes.Num());
	TArray<FOpen> Heap;
	Cost[A] = 0.f;
	Heap.HeapPush(FOpen{ 0.f, A });
	while (Heap.Num() > 0)
	{
		FOpen Cur;
		Heap.HeapPop(Cur);
		if (Cur.N == B) break;
		if (Cur.F > Cost[Cur.N] + FVector::Dist(Nodes[Cur.N], Nodes[B]) + 1.f) continue;   // oude invoer
		for (const int32 N : Links[Cur.N])
		{
			const float New = Cost[Cur.N] + FVector::Dist(Nodes[Cur.N], Nodes[N]) * (Openness[N] == 8 ? 1.f : 1.8f);
			if (New >= Cost[N]) continue;
			Cost[N] = New;
			Prev[N] = Cur.N;
			Heap.HeapPush(FOpen{ New + float(FVector::Dist(Nodes[N], Nodes[B])), N });
		}
	}
	if (A != B && Prev[B] < 0) return Out;
	for (int32 N = B; N >= 0; N = Prev[N]) Out.Add(Nodes[N]);
	Algo::Reverse(Out);
	return Out;
}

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
	if (At(C, Z) >= 0) return;
	static const FCollisionShape Body = FCollisionShape::MakeCapsule(BodyRadius, (BodyHeight - Step) * 0.5f);
	const FCollisionQueryParams Q = NavQuery(World);
	FVector Top(C.X * Cell, C.Y * Cell, Z + MaxStep + 30.f);
	const FVector Down(0, 0, MaxStep * 2.f + 30.f);
	FHitResult Hit;
	if (!World->LineTraceSingleByChannel(Hit, Top, Top - Down, ECC_Pawn, Q)) return;
	if (Hit.ImpactNormal.Z < 0.72f)
	{
		// Precies op de naad tussen twee vloerdelen lijkt het een wand: ernaast nog eens meten
		Top += FVector(3, 3, 0);
		if (!World->LineTraceSingleByChannel(Hit, Top, Top - Down, ECC_Pawn, Q)) return;
	}
	if (Hit.bStartPenetrating || Hit.ImpactNormal.Z < 0.72f) return;
	const FVector P = Hit.ImpactPoint;
	for (auto It = ByCell.CreateConstKeyIterator(C); It; ++It) if (FMath::Abs(Nodes[It.Value()].Z - P.Z) < 100.0) return;   // al gevonden
	if (World->OverlapBlockingTestByChannel(P + FVector(0, 0, Step + (BodyHeight - Step) * 0.5f), FQuat::Identity, ECC_Pawn, Body, Q)) return;
	ByCell.Add(C, Nodes.Num());
	Nodes.Add(P);
	Indoor.Add(World->LineTraceTestByChannel(P + FVector(0, 0, 150.f), P + FVector(0, 0, 900.f), ECC_Pawn, Q));
}

int32 FFNavGrid::At(const FIntPoint& C, float Z) const
{
	for (auto It = ByCell.CreateConstKeyIterator(C); It; ++It) if (FMath::Abs(Nodes[It.Value()].Z - Z) <= Step + 2.f) return It.Value();
	return -1;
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

int32 FFNavGrid::Nearest(const FVector& Pos, float MaxDist, int32 MinOpen) const
{
	const FIntPoint C = CellOf(Pos);
	const int32 R = FMath::CeilToInt32(MaxDist / Cell);
	int32 Best = -1;
	double BestD = double(MaxDist) * MaxDist;
	for (int32 X = -R; X <= R; X++)
	{
		for (int32 Y = -R; Y <= R; Y++)
		{
			for (auto It = ByCell.CreateConstKeyIterator(C + FIntPoint(X, Y)); It; ++It)
			{
				FVector D = Nodes[It.Value()] - Pos;
				if (FMath::Abs(D.Z) < 160.0) D.Z *= 0.3;           // verder weg = andere verdieping
				if (D.SizeSquared() < BestD && (MinOpen == 0 || Openness[It.Value()] >= MinOpen)) { BestD = D.SizeSquared(); Best = It.Value(); }
			}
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

TArray<int32> FFNavGrid::StepsFrom(int32 Start) const
{
	TArray<int32> Steps, Queue;
	Steps.Init(-1, Nodes.Num());
	if (!Steps.IsValidIndex(Start)) return Steps;
	Queue.Reserve(Nodes.Num());
	Queue.Add(Start);
	Steps[Start] = 0;
	for (int32 i = 0; i < Queue.Num(); i++)
	{
		const int32 From = Queue[i];
		for (const int32 N : Links[From]) if (Steps[N] < 0) { Steps[N] = Steps[From] + 1; Queue.Add(N); }
	}
	return Steps;
}

TArray<int32> FFNavGrid::Spots(int32 Every, int32 MinOpen, int32 MaxOpen) const
{
	const auto Block = [this](int32 i) { return FIntPoint(FMath::RoundToInt32(Nodes[i].X / 600.0), FMath::RoundToInt32(Nodes[i].Y / 600.0)); };
	TArray<int32> In, Out;
	TSet<FIntPoint> Near;
	int32 Rooms = 0;
	for (int32 i = 0; i < Nodes.Num(); i += Every)
	{
		if (Indoor[i] && Openness[i] == 8) { Rooms += Every; Near.Add(Block(i)); }
		if (Openness[i] >= MinOpen && Openness[i] <= MaxOpen) (Indoor[i] ? In : Out).Add(i);
	}
	for (const int32 i : Out) if (Rooms < 400 || Near.Contains(Block(i))) In.Add(i);
	return In;
}

void FFNavGrid::Spread(const TArray<FVector>& From, int32 Count, double MinDist, TArray<FVector>& Out)
{
	if (From.Num() == 0) return;
	TArray<double> Dist;
	Dist.Init(MAX_dbl, From.Num());
	int32 Pick = 0;
	if (Out.Num() == 0)
	{
		FVector Center = FVector::ZeroVector;
		for (const FVector& P : From) Center += P;
		Center /= From.Num();
		for (int32 i = 0; i < From.Num(); i++) if (FVector::DistSquared(From[i], Center) < FVector::DistSquared(From[Pick], Center)) Pick = i;
	}
	else
	{
		for (int32 i = 0; i < From.Num(); i++)
		{
			for (const FVector& O : Out) Dist[i] = FMath::Min(Dist[i], FVector::DistSquared(From[i], O));
			if (Dist[i] > Dist[Pick]) Pick = i;
		}
		if (Dist[Pick] < MinDist * MinDist) return;
	}
	while (Out.Num() < Count)
	{
		const FVector Here = From[Pick];
		Out.Add(Here);
		Pick = 0;
		for (int32 i = 0; i < From.Num(); i++)
		{
			Dist[i] = FMath::Min(Dist[i], FVector::DistSquared(From[i], Here));
			if (Dist[i] > Dist[Pick]) Pick = i;
		}
		if (Dist[Pick] < MinDist * MinDist) break;
	}
}

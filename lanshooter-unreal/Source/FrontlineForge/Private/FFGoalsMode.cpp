#include "FFGoalsMode.h"
#include "FFBotController.h"
#include "FFCharacter.h"
#include "FFGoalState.h"
#include "FFMapBuilder.h"
#include "FFPlayerController.h"
#include "FFPlayerState.h"
#include "FFWeapons.h"
#include "Engine/HitResult.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "GameFramework/PlayerStart.h"
#include "Kismet/GameplayStatics.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"
#include "TimerManager.h"

AFFGoalsMode::AFFGoalsMode()
{
	PrimaryActorTick.bCanEverTick = true;
	GameStateClass = AFFGoalState::StaticClass();
	Mode = FFGoals::Rescue;
}

static FString GoalSetting(const FString& Options, const TCHAR* Option, const TCHAR* Env)
{
	const FString V = UGameplayStatics::ParseOption(Options, Option);
	return V.IsEmpty() ? FPlatformMisc::GetEnvironmentVariable(Env) : V;
}

void AFFGoalsMode::InitGame(const FString& MapName, const FString& Options, FString& ErrorMessage)
{
	Super::InitGame(MapName, Options, ErrorMessage);
	const FName Asked(*GoalSetting(Options, TEXT("Mode"), TEXT("LANSHOOTER_MODE")).ToLower());
	if (FFGoals::IsGoalMode(Asked)) Mode = Asked;
	const FFModeInfo* Info = FFGoals::Find(Mode);
	const int32 Limit = FCString::Atoi(*GoalSetting(Options, TEXT("Score"), TEXT("LANSHOOTER_SCORE_LIMIT")));
	const float Minutes = FCString::Atof(*GoalSetting(Options, TEXT("Minutes"), TEXT("LANSHOOTER_ROUND_MINUTES")));
	ScoreLimit = Limit > 0 ? Limit : Info->Limit;
	RoundMinutes = Minutes > 0.f ? Minutes : FFGoals::RoundMinutes;
	BotsWanted = FMath::Clamp(FCString::Atoi(*GoalSetting(Options, TEXT("Bots"), TEXT("LANSHOOTER_BOTS"))), 0, MaxPerTeam * 2);
	UE_LOG(LogTemp, Display, TEXT("[Doelen] modus %s: tot %d punten, %d bots"), *Info->Name, ScoreLimit, BotsWanted);
}

void AFFGoalsMode::InitGameState()
{
	Super::InitGameState();
	if (AFFGoalState* GS = State()) GS->Mode = Mode;
}

AFFGoalState* AFFGoalsMode::State() const { return GetGameState<AFFGoalState>(); }

uint8 AFFGoalsMode::TeamOf(const AFFCharacter* C)
{
	const AFFPlayerState* PS = C ? C->GetPlayerState<AFFPlayerState>() : nullptr;
	return PS ? PS->Team : 0;
}

bool AFFGoalsMode::IsUp(const AFFCharacter* C) { return IsValid(C) && !C->bDead && C->Controller && TeamOf(C) != 0; }

// ------------------------------------------------------------------ meedoen

void AFFGoalsMode::RequestTeam(AFFPlayerController* PC, uint8 Team)
{
	// Een mens gaat voor een bot
	if ((Team == 1 || Team == 2) && CountTeam(Team, PC) >= MaxPerTeam) DropBot(Team);
	Super::RequestTeam(PC, Team);
	NextBalance = 0.0;
}

void AFFGoalsMode::SpawnPlayer(AController* C)
{
	if (!C || !bMapReady) return;
	if (Is(FFGoals::LastTeam) && State()->GetPhase() != EFFGoalPhase::Warmup)
	{
		const bool bInTime = State()->GetPhase() == EFFGoalPhase::Running && GetWorld()->GetTimeSeconds() - DuelBegan < 8.0;
		if (!bInTime || Out.Contains(C)) return;       // volgende ronde weer
	}
	Super::SpawnPlayer(C);
}

void AFFGoalsMode::RespawnLater(AController* C)
{
	if (!Is(FFGoals::LastTeam) || State()->GetPhase() == EFFGoalPhase::Warmup) { Super::RespawnLater(C); return; }
	Out.Add(C);
	// Even zien wat er gebeurde, daarna rondkijken tot de volgende ronde
	TWeakObjectPtr<AFFPlayerController> Weak(Cast<AFFPlayerController>(C));
	if (!Weak.IsValid()) return;
	FTimerHandle H;
	GetWorldTimerManager().SetTimer(H, FTimerDelegate::CreateWeakLambda(this, [Weak]()
	{
		AFFPlayerController* PC = Weak.Get();
		AFFCharacter* Ch = PC ? Cast<AFFCharacter>(PC->GetPawn()) : nullptr;
		if (!Ch || !Ch->bDead) return;
		PC->UnPossess();
		Ch->Destroy();
		PC->ChangeState(NAME_Spectating);
		PC->ClientGotoState(NAME_Spectating);
	}), 3.f, false);
}

// ------------------------------------------------------------------ elke stap

void AFFGoalsMode::Tick(float Dt)
{
	Super::Tick(Dt);
	AFFGoalState* GS = State();
	if (!GS) return;
	const double Now = GetWorld()->GetTimeSeconds();
	if (!bMapReady)
	{
		if (--WaitFrames > 0) return;
		BuildMapData();
		BalanceBots();
		StartRound();
		return;
	}
	if (Now >= NextBalance) { NextBalance = Now + 1.0; BalanceBots(); }
	if (GS->WinnerTeam != 0) return;

	Alive.Reset();
	for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It) if (IsUp(*It)) Alive.Add(*It);
	if (Is(FFGoals::Rescue)) TickRescue(Now, Dt);
	else if (Is(FFGoals::Flag)) TickFlags(Now);
	else if (Is(FFGoals::Zones)) TickZones(Now, Dt);
	else TickDuel(Now);
	if (GS->WinnerTeam != 0 || !Grid) return;

	for (const TObjectPtr<AFFBotController>& B : Bots)
	{
		AFFCharacter* Me = B ? Cast<AFFCharacter>(B->GetPawn()) : nullptr;
		if (IsUp(Me)) Think(B, Me, Now, Dt);
	}
#if !UE_BUILD_SHIPPING
	// Zelftest: de speler achter dit scherm speelt vanzelf mee
	static const bool bTest = FParse::Param(FCommandLine::Get(), TEXT("odtest"));
	APlayerController* Host = bTest ? GetWorld()->GetFirstPlayerController() : nullptr;
	AFFCharacter* Mine = Host && Host->IsLocalController() ? Cast<AFFCharacter>(Host->GetPawn()) : nullptr;
	if (IsUp(Mine)) Think(Host, Mine, Now, Dt);
#endif
}

void AFFGoalsMode::StartRound()
{
	if (!bMapReady) return;                                    // Tick begint zodra de map er is
	Out.Empty();
	State()->Phase = static_cast<uint8>(Is(FFGoals::LastTeam) ? EFFGoalPhase::Warmup : EFFGoalPhase::Running);
	ResetGoals();
	Super::StartRound();
}

void AFFGoalsMode::CheckRoundTimer()
{
	if (bMapReady && !Is(FFGoals::LastTeam)) Super::CheckRoundTimer();
}

void AFFGoalsMode::AddPoints(int32 T1, int32 T2)
{
	AFFGoalState* GS = State();
	if (GS->WinnerTeam != 0) return;
	GS->Team1Score += T1;
	GS->Team2Score += T2;
	if (FMath::Max(GS->Team1Score, GS->Team2Score) >= ScoreLimit) EndRound(GS->Team1Score == GS->Team2Score ? 3 : (GS->Team1Score > GS->Team2Score ? 1 : 2));
}

void AFFGoalsMode::Point(AFFPlayerState* PS)
{
	if (!PS) return;
	PS->Goals++;
	PS->SetScore(PS->GetScore() + 300.f);
}

void AFFGoalsMode::News(const FString& Text, uint8 Team) { State()->MulticastNews(Text, Team); }

int32 AFFGoalsMode::Living(uint8 Team) const
{
	int32 N = 0;
	for (const AFFCharacter* C : Alive) N += IsUp(C) && TeamOf(C) == Team;
	return N;
}

// ------------------------------------------------------------------ plekken in de map

FCollisionQueryParams AFFGoalsMode::MapOnly() const
{
	FCollisionQueryParams Q(SCENE_QUERY_STAT(FFDoelen), true);
	for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It) Q.AddIgnoredActor(*It);
	return Q;
}

bool AFFGoalsMode::Blocked(const FVector& A, const FVector& B) const
{
	return GetWorld()->LineTraceTestByChannel(A, B, ECC_Pawn, MapOnly());
}

FVector AFFGoalsMode::OnFloor(const FVector& P) const
{
	const int32 N = Grid ? Grid->Nearest(P, 300.f) : -1;
	return N >= 0 ? Grid->Nodes[N] : P;
}

static TArray<FVector> GoalSpawns(const UWorld* World, uint8 Team)
{
	TArray<FVector> Res;
	for (const APlayerStart* S : AFFMapBuilder::FindStarts(World, Team == 1 ? FName("Team1") : FName("Team2"))) Res.Add(S->GetActorLocation());
	if (Res.Num() == 0) for (const FTransform& T : AFFMapBuilder::GetSpawns(Team)) Res.Add(T.GetLocation());
	return Res;
}

void AFFGoalsMode::BuildMapData()
{
	const double T0 = FPlatformTime::Seconds();
	TArray<FVector> Seeds = GoalSpawns(GetWorld(), 1);
	Seeds.Append(GoalSpawns(GetWorld(), 2));
	Grid = FFNavGrid::Build(GetWorld(), Seeds);
	bMapReady = true;
	if (Grid) for (const int32 i : Grid->Spots(2)) Area.Add(Grid->Nodes[i]);
	else UE_LOG(LogTemp, Warning, TEXT("[Doelen] geen loopbare vloer gevonden"));

	for (int32 t = 0; t < 2; t++) Bases[t] = FindBase(static_cast<uint8>(t + 1));
	if (Is(FFGoals::Flag) && Grid)
	{
		const FVector S[2] = { Bases[0].Pos, Bases[1].Pos };
		for (int32 t = 0; t < 2; t++) if (!Bases[t].bMarked) Bases[t].Pos = FlagSpot(S[t], S[1 - t]);
	}
	if (Is(FFGoals::Rescue)) FindSpots();
	UE_LOG(LogTemp, Display, TEXT("[Doelen] %d loopbare plekken, %d verstopplekken (%.0f ms)"), Grid ? Grid->Nodes.Num() : 0, Spots.Num(), (FPlatformTime::Seconds() - T0) * 1000.0);
}

/** Thuisplek van een team: ophaalpunt uit het level, anders het midden van de spawnplekken. */
AFFGoalsMode::FBase AFFGoalsMode::FindBase(uint8 Team) const
{
	FBase Res;
	for (TActorIterator<AActor> It(GetWorld()); It; ++It)
	{
		if (!It->ActorHasTag("Rescue") || !It->ActorHasTag(Team == 1 ? FName("Team1") : FName("Team2"))) continue;
		Res.Pos = OnFloor(It->GetActorLocation());
		Res.bMarked = true;
		for (const FName& Tag : It->Tags)
		{
			const float Meters = FCString::Atof(*Tag.ToString());
			if (Meters > 0.f) Res.Radius = Meters * 100.f;
		}
		return Res;
	}
	const TArray<FVector> Starts = GoalSpawns(GetWorld(), Team);
	if (Starts.Num() == 0) return Res;
	for (const FVector& P : Starts) Res.Pos += P / Starts.Num();
	if (!Grid) return Res;
	int32 N = Grid->Nearest(Res.Pos, 800.f, 8);
	if (N < 0) N = Grid->Nearest(Starts[0], 400.f);
	if (N >= 0) Res.Pos = Grid->Nodes[N];
	return Res;
}

/** Plek voor een vlag: open, en een stuk van de spawn af richting de tegenstander. Vlak op de spawn staan er altijd verse verdedigers bij. */
FVector AFFGoalsMode::FlagSpot(const FVector& Spawn, const FVector& Other) const
{
	const TArray<int32> Mine = Grid->StepsFrom(Grid->Nearest(Spawn, 300.f)), Theirs = Grid->StepsFrom(Grid->Nearest(Other, 300.f));
	const float Far = FFGoals::FlagFromSpawn / FFNavGrid::Cell;
	FVector Best = Spawn;
	float Top = -MAX_flt;
	for (const int32 i : Grid->Spots(2))
	{
		if (Mine[i] < 0 || Theirs[i] < 0) continue;
		const float V = -FMath::Abs(Mine[i] - Far) - Theirs[i] * 0.3f;
		if (V > Top) { Top = V; Best = Grid->Nodes[i]; }
	}
	return Best;
}

bool AFFGoalsMode::FarFromBases(const FVector& P) const
{
	return FVector::Dist(P, Bases[0].Pos) > 800.0 && FVector::Dist(P, Bases[1].Pos) > 800.0;
}

/** De kant op waar de meeste ruimte is. */
float AFFGoalsMode::OpenYaw(const FVector& P) const
{
	const FVector From = P + FVector(0, 0, 100);
	const FCollisionQueryParams Q = MapOnly();
	float Best = 0.f;
	double Far = -1.0;
	for (int32 i = 0; i < 8; i++)
	{
		FHitResult Hit;
		const double D = GetWorld()->LineTraceSingleByChannel(Hit, From, From + FRotator(0.f, i * 45.f, 0.f).Vector() * 4000.0, ECC_Pawn, Q) ? Hit.Distance : 4000.0;
		if (D > Far) { Far = D; Best = i * 45.f; }
	}
	return Best;
}

/** Verstopplekken uit het level, of anders langs muren en in hoeken, verspreid over de map. */
void AFFGoalsMode::FindSpots()
{
	for (TActorIterator<AActor> It(GetWorld()); It; ++It)
	{
		if (!It->ActorHasTag("Survivor")) continue;
		const FVector P = It->GetActorLocation();
		if (Grid && Grid->Nearest(P, 160.f) < 0)
		{
			UE_LOG(LogTemp, Warning, TEXT("[Doelen] verstopplek %s is niet te bereiken, overgeslagen"), *It->GetName());
			continue;
		}
		FSpot& S = Spots.AddDefaulted_GetRef();
		S.Pos = P;
		S.Yaw = It->GetActorRotation().Yaw;
		S.Pose = It->ActorHasTag("lig") ? 1 : (It->ActorHasTag("hurk") ? 2 : 0);
	}
	if (Spots.Num() >= FFGoals::MinLost || !Grid) return;
	TArray<FVector> From, Found;
	for (const int32 i : Grid->Spots(1, 3, 5)) if (FarFromBases(Grid->Nodes[i])) From.Add(Grid->Nodes[i]);
	for (const FSpot& S : Spots) Found.Add(S.Pos);
	const int32 Had = Found.Num();
	FFNavGrid::Spread(From, 18, 400.0, Found);
	for (int32 i = Had; i < Found.Num(); i++)
	{
		FSpot& S = Spots.AddDefaulted_GetRef();
		S.Pos = Found[i];
		S.Yaw = OpenYaw(Found[i]);
		S.Pose = static_cast<uint8>(i % 3);
	}
}

/** Zones uit het level (tag Zone + A, B of C), anders B in het midden en A en C aan weerszijden, eerlijk verdeeld naar loopafstand. */
TArray<FVector> AFFGoalsMode::FindZones() const
{
	TArray<FVector> Res;
	for (const TCHAR* Letter : { TEXT("A"), TEXT("B"), TEXT("C") })
	{
		for (TActorIterator<AActor> It(GetWorld()); It; ++It)
		{
			if (It->ActorHasTag("Zone") && It->ActorHasTag(FName(Letter))) { Res.Add(OnFloor(It->GetActorLocation())); break; }
		}
	}
	if (Res.Num() > 0 || !Grid) return Res;
	const TArray<int32> D0 = Grid->StepsFrom(Grid->Nearest(Bases[0].Pos, 300.f)), D1 = Grid->StepsFrom(Grid->Nearest(Bases[1].Pos, 300.f));
	TArray<int32> Open;
	for (const int32 i : Grid->Spots(2)) if (D0[i] >= 0 && D1[i] >= 0 && FarFromBases(Grid->Nodes[i])) Open.Add(i);
	if (Open.Num() == 0) return Res;
	const auto Skew = [&](int32 n) { return FMath::Abs(D0[n] - D1[n]) / FMath::Max(1.0, double(D0[n] + D1[n])); };
	const auto Meters = [&](int32 n, const FVector& P) { return FVector::Dist(Grid->Nodes[n], P) / 100.0; };
	const auto Pick = [&](TFunctionRef<double(int32)> Value)
	{
		int32 Best = Open[0];
		double Top = -MAX_dbl;
		for (const int32 n : Open)
		{
			const double V = Value(n);
			if (V > Top) { Top = V; Best = n; }
		}
		return Grid->Nodes[Best];
	};
	const FVector Center = (Bases[0].Pos + Bases[1].Pos) * 0.5;
	const FVector B = Pick([&](int32 n) { return -Skew(n) * 60.0 - Meters(n, Center); });
	const FVector A = Pick([&](int32 n) { return FMath::Min(Meters(n, B), 25.0) - Skew(n) * 30.0; });
	const FVector C = Pick([&](int32 n) { return FMath::Min3(Meters(n, B), 25.0, Meters(n, A)) - Skew(n) * 30.0; });
	Res = { A, B, C };
	return Res;
}

// ------------------------------------------------------------------ doelen klaarzetten

AFFGoal* AFFGoalsMode::AddGoal(EFFGoalKind Kind, const FVector& Pos, uint8 Team)
{
	AFFGoal* G = GetWorld()->SpawnActor<AFFGoal>(AFFGoal::StaticClass(), FTransform(Pos));
	if (!G) return nullptr;
	G->Kind = static_cast<uint8>(Kind);
	G->Pos = G->Home = Pos;
	G->Team = Team;
	Goals.Add(G);
	return G;
}

void AFFGoalsMode::ResetGoals()
{
	for (const TObjectPtr<AFFGoal>& G : Goals) if (IsValid(G)) G->Destroy();
	Goals.Reset();
	const double Now = GetWorld()->GetTimeSeconds();
	if (Is(FFGoals::Rescue))
	{
		for (uint8 t = 1; t <= 2; t++) if (AFFGoal* G = AddGoal(EFFGoalKind::Rescue, Bases[t - 1].Pos, t)) G->Radius = Bases[t - 1].Radius;
		for (int32 i = LostWanted(); i > 0; i--) AddLost();
		NextLost = Now + FFGoals::NewLostAfter;
	}
	else if (Is(FFGoals::Flag))
	{
		for (uint8 t = 1; t <= 2; t++) if (AFFGoal* G = AddGoal(EFFGoalKind::Flag, Bases[t - 1].Pos, t)) G->Radius = FFGoals::TouchRadius;
	}
	else if (Is(FFGoals::Zones))
	{
		const TArray<FVector> Zones = FindZones();
		for (int32 i = 0; i < Zones.Num(); i++)
		{
			AFFGoal* G = AddGoal(EFFGoalKind::Zone, Zones[i], 0);
			if (!G) continue;
			G->Sub = static_cast<uint8>(i);
			G->Radius = FFGoals::ZoneRadius;
		}
		NextZonePoint = Now + FFGoals::ZonePointEvery;
	}
}

// ------------------------------------------------------------------ Redding

int32 AFFGoalsMode::LostWanted() const { return FMath::Min(FFGoals::LostCount(CountTeam(1) + CountTeam(2)), Spots.Num()); }

/** Niet waar al iemand zit, en liefst niet onder de ogen van een speler. */
void AFFGoalsMode::AddLost()
{
	int32 Best = -1;
	double Top = -MAX_dbl;
	for (int32 i = 0; i < Spots.Num(); i++)
	{
		const FVector P = Spots[i].Pos;
		if (Goals.ContainsByPredicate([&](const TObjectPtr<AFFGoal>& G) { return G->GetKind() == EFFGoalKind::Person && (G->Spot == i || FVector::Dist(G->Pos, P) < 200.0); })) continue;
		double Near = 20.0;
		for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It) if (IsUp(*It)) Near = FMath::Min(Near, FVector::Dist(It->GetFeet(), P) / 100.0);
		const double V = FMath::FRand() * 15.0 + Near * 0.6;
		if (V > Top) { Top = V; Best = i; }
	}
	AFFGoal* G = Best >= 0 ? AddGoal(EFFGoalKind::Person, Spots[Best].Pos, 0) : nullptr;
	if (!G) return;
	G->Spot = Best;
	G->Yaw = Spots[Best].Yaw;
	G->Sub = Spots[Best].Pose;
	G->Look = static_cast<uint8>(FMath::RandHelper(120));
}

int32 AFFGoalsMode::Followers(const AFFCharacter* C) const
{
	const AFFPlayerState* PS = C ? C->GetPlayerState<AFFPlayerState>() : nullptr;
	int32 N = 0;
	for (const TObjectPtr<AFFGoal>& G : Goals) N += PS && G->GetKind() == EFFGoalKind::Person && G->GetState() == EFFGoalState::Moving && G->Who == PS;
	return N;
}

bool AFFGoalsMode::CanFind(const AFFCharacter* C, const AFFGoal* G) const
{
	return IsUp(C) && FFGoals::Near(C->GetFeet(), G->Pos, FFGoals::FindRadius) && Followers(C) < FFGoals::MaxFollowers
		&& !Blocked(C->GetPawnViewLocation(), G->Pos + FVector(0, 0, 70));
}

void AFFGoalsMode::TickRescue(double Now, float Dt)
{
	TArray<AFFGoal*> Lost;
	for (const TObjectPtr<AFFGoal>& G : Goals) if (G->GetKind() == EFFGoalKind::Person) Lost.Add(G);
	if (Lost.Num() >= LostWanted()) NextLost = Now + FFGoals::NewLostAfter;
	else if (Now >= NextLost)
	{
		NextLost = Now + FFGoals::NewLostAfter;
		AddLost();
		News(TEXT("Er is weer iemand vermist"), 0);
	}
	for (AFFGoal* G : Lost)
	{
		if (G->GetState() == EFFGoalState::Moving)
		{
			Follow(G, Dt);
			if (State()->WinnerTeam != 0) return;
			continue;
		}
		const AFFCharacter* Helper = G->Who ? Cast<AFFCharacter>(G->Who->GetPawn()) : nullptr;
		if (G->GetState() != EFFGoalState::Finding || !CanFind(Helper, G))
		{
			Helper = nullptr;
			double Near = MAX_dbl;
			for (const AFFCharacter* C : Alive)
			{
				const double D = FVector::Dist(C->GetFeet(), G->Pos);
				if (D < Near && CanFind(C, G)) { Near = D; Helper = C; }
			}
			G->Who = Helper ? Helper->GetPlayerState<AFFPlayerState>() : nullptr;
			G->Progress = 0.f;
			G->SetState(Helper ? EFFGoalState::Finding : (G->bFound ? EFFGoalState::Dropped : EFFGoalState::Idle));
			if (!Helper) continue;
		}
		G->Progress += Dt / FFGoals::FindTime;
		if (G->Progress < 1.f) continue;
		G->Progress = 0.f;
		G->SetState(EFFGoalState::Moving);
		G->Team = TeamOf(Helper);
		G->Trail.Reset();
		News(G->Who->GetPlayerName() + (G->bFound ? TEXT(" neemt een vermiste mee") : TEXT(" heeft iemand gevonden")), G->Team);
		G->bFound = true;
	}
}

/** In het spoor van de redder lopen, tot bij zijn ophaalpunt. */
void AFFGoalsMode::Follow(AFFGoal* G, float Dt)
{
	const AFFCharacter* C = G->Who ? Cast<AFFCharacter>(G->Who->GetPawn()) : nullptr;
	if (!IsUp(C) || TeamOf(C) != G->Team)
	{
		G->SetState(EFFGoalState::Dropped);
		G->Who = nullptr;
		G->Team = 0;
		G->Trail.Reset();
		return;
	}
	const FVector Lead = C->GetFeet();
	if (FVector::Dist(Lead, G->Trail.Num() > 0 ? G->Trail.Last() : FVector(G->Pos)) > 30.0)
	{
		FHitResult Hit;
		if (GetWorld()->LineTraceSingleByChannel(Hit, Lead + FVector(0, 0, 50), Lead - FVector(0, 0, 60), ECC_Pawn, MapOnly())) G->Trail.Add(Hit.ImpactPoint);
	}
	int32 Place = 1;
	for (const TObjectPtr<AFFGoal>& O : Goals)
	{
		if (O == G) break;
		Place += O->GetKind() == EFFGoalKind::Person && O->GetState() == EFFGoalState::Moving && O->Who == G->Who;
	}
	const FVector Old = G->Pos;
	FVector At = Old;
	double Left = FFGoals::FollowSpeed * Dt;
	while (Left > 0.0 && G->Trail.Num() > 0 && !FFGoals::Near(At, Lead, FFGoals::FollowGap * Place))
	{
		const FVector To = G->Trail[0] - At;
		const double D = To.Size();
		if (D <= Left) { At = G->Trail[0]; G->Trail.RemoveAt(0); Left -= D; }
		else { At += To * (Left / D); Left = 0.0; }
	}
	G->Pos = At;
	FVector Dir = (At - Old) * FVector(1, 1, 0);
	if (Dir.IsNearlyZero(0.1)) Dir = (Lead - At) * FVector(1, 1, 0);
	if (!Dir.IsNearlyZero(0.1)) G->Yaw = FMath::FixedTurn(G->Yaw, float(Dir.Rotation().Yaw), 540.f * Dt);

	const FBase& Base = Bases[G->Team - 1];
	if (!FFGoals::Near(At, Base.Pos, Base.Radius)) return;
	const uint8 Team = G->Team;
	Point(G->Who);
	News(G->Who->GetPlayerName() + TEXT(" heeft iemand gered!"), Team);
	Goals.Remove(G);
	G->Destroy();
	AddPoints(Team == 1, Team == 2);
}

// ------------------------------------------------------------------ Vlaggenroof

void AFFGoalsMode::FlagHome(AFFGoal* G)
{
	G->SetState(EFFGoalState::Idle);
	G->Who = nullptr;
	G->Pos = G->Home;
	G->Yaw = 0.f;
	G->Progress = 0.f;
}

void AFFGoalsMode::DropFlag(AFFGoal* G, double Now)
{
	G->Who = nullptr;
	G->Progress = 0.f;
	FHitResult Hit;
	const FVector From = FVector(G->Pos) + FVector(0, 0, 80);
	if (!GetWorld()->LineTraceSingleByChannel(Hit, From, From - FVector(0, 0, 3000), ECC_Pawn, MapOnly())) { FlagHome(G); return; }
	G->SetState(EFFGoalState::Dropped);
	G->Pos = Hit.ImpactPoint;
	G->Timer = Now + FFGoals::FlagReturn;
	News(FString::Printf(TEXT("De vlag van %s ligt op de grond"), *State()->GetTeamName(G->Team)), G->Team);
}

void AFFGoalsMode::TickFlags(double Now)
{
	if (Goals.Num() != 2) return;
	for (int32 i = 0; i < 2; i++)
	{
		AFFGoal* G = Goals[i];
		const FString Name = State()->GetTeamName(G->Team);
		if (G->GetState() == EFFGoalState::Moving)
		{
			const AFFCharacter* C = G->Who ? Cast<AFFCharacter>(G->Who->GetPawn()) : nullptr;
			if (!IsUp(C) || TeamOf(C) == G->Team) { DropFlag(G, Now); continue; }
			G->Pos = C->GetFeet();
			G->Yaw = C->GetActorRotation().Yaw;
			const uint8 Team = TeamOf(C);
			AFFGoal* Own = Goals[1 - i];
			if (!FFGoals::Near(G->Pos, Own->Home, FFGoals::TouchRadius + 30.f)) continue;
			if (Own->GetState() != EFFGoalState::Idle)
			{
				if (G->Progress <= 0.f)
				{
					G->Progress = 1.f;
					if (AFFPlayerController* PC = Cast<AFFPlayerController>(C->Controller)) PC->ClientMessageNL(TEXT("Eerst jullie eigen vlag terughalen"));
				}
				continue;
			}
			AFFPlayerState* Hero = G->Who;
			FlagHome(G);
			Point(Hero);
			News(Hero->GetPlayerName() + TEXT(" scoort met de vlag!"), Team);
			AddPoints(Team == 1, Team == 2);
			return;
		}
		if (G->GetState() == EFFGoalState::Dropped && Now >= G->Timer)
		{
			FlagHome(G);
			News(FString::Printf(TEXT("De vlag van %s staat weer thuis"), *Name), G->Team);
			continue;
		}
		AFFCharacter* Best = nullptr;
		double Near = MAX_dbl;
		for (AFFCharacter* C : Alive)
		{
			const double D = FVector::Dist(C->GetFeet(), G->Pos);
			if (D < Near && FFGoals::Near(C->GetFeet(), G->Pos, FFGoals::TouchRadius) && (TeamOf(C) != G->Team || G->GetState() == EFFGoalState::Dropped)) { Near = D; Best = C; }
		}
		AFFPlayerState* PS = Best ? Best->GetPlayerState<AFFPlayerState>() : nullptr;
		if (!PS) continue;
		if (PS->Team == G->Team)
		{
			FlagHome(G);
			News(FString::Printf(TEXT("%s brengt de vlag van %s terug"), *PS->GetPlayerName(), *Name), G->Team);
		}
		else
		{
			G->SetState(EFFGoalState::Moving);
			G->Who = PS;
			G->Progress = 0.f;
			News(FString::Printf(TEXT("%s heeft de vlag van %s!"), *PS->GetPlayerName(), *Name), PS->Team);
		}
	}
}

// ------------------------------------------------------------------ Zones

/** Progress loopt van -1 (Team 2) tot +1 (Team 1). Door de 0 heen = weer van niemand. */
void AFFGoalsMode::TickZones(double Now, float Dt)
{
	for (const TObjectPtr<AFFGoal>& G : Goals)
	{
		int32 N[2] = { 0, 0 };
		for (const AFFCharacter* C : Alive) if (FFGoals::Near(C->GetFeet(), G->Pos, G->Radius)) N[TeamOf(C) - 1]++;
		const int32 Diff = FMath::Clamp(N[0] - N[1], -FFGoals::MaxCapturers, FFGoals::MaxCapturers);
		const float Hold = G->Team == 1 ? 1.f : (G->Team == 2 ? -1.f : 0.f);
		if (Diff != 0) G->Progress = FMath::Clamp(G->Progress + Diff * Dt / FFGoals::CaptureTime, -1.f, 1.f);
		else if (N[0] == 0) G->Progress = FMath::FInterpConstantTo(G->Progress, Hold, Dt, 0.5f / FFGoals::CaptureTime);
		G->SetState(N[0] > 0 && N[1] > 0 ? EFFGoalState::Finding : (FMath::Abs(G->Progress - Hold) > 0.01f ? EFFGoalState::Moving : EFFGoalState::Idle));
		if ((G->Team == 1 && G->Progress <= 0.f) || (G->Team == 2 && G->Progress >= 0.f))
		{
			News(FString::Printf(TEXT("%s is zone %s kwijt"), *State()->GetTeamName(G->Team), *G->Letter()), 3 - G->Team);
			G->Team = 0;
		}
		const uint8 Full = G->Progress >= 1.f ? 1 : (G->Progress <= -1.f ? 2 : 0);
		if (Full == 0 || G->Team == Full) continue;
		G->Team = Full;
		for (const AFFCharacter* C : Alive) if (TeamOf(C) == Full && FFGoals::Near(C->GetFeet(), G->Pos, G->Radius)) Point(C->GetPlayerState<AFFPlayerState>());
		News(FString::Printf(TEXT("%s heeft zone %s"), *State()->GetTeamName(Full), *G->Letter()), Full);
	}
	if (Now < NextZonePoint) return;
	NextZonePoint += FFGoals::ZonePointEvery;
	int32 Held[2] = { 0, 0 };
	for (const TObjectPtr<AFFGoal>& G : Goals) if (G->Team != 0) Held[G->Team - 1]++;
	if (Held[0] + Held[1] > 0) AddPoints(Held[0], Held[1]);
}

// ------------------------------------------------------------------ Laatste Team

void AFFGoalsMode::RespawnAll()
{
	TArray<AController*> List;
	for (APlayerState* P : State()->PlayerArray)
	{
		const AFFPlayerState* PS = Cast<AFFPlayerState>(P);
		AController* C = PS && PS->Team != 0 ? Cast<AController>(PS->GetOwner()) : nullptr;
		if (C) List.Add(C);
	}
	for (AController* C : List) SpawnPlayer(C);
}

void AFFGoalsMode::TickDuel(double Now)
{
	AFFGoalState* GS = State();
	const EFFGoalPhase Phase = GS->GetPhase();
	const bool bBoth = CountTeam(1) > 0 && CountTeam(2) > 0;
	if (Phase == EFFGoalPhase::Warmup)
	{
		if (bBoth) StartDuel();
		return;
	}
	if (!bBoth)                                                // niemand meer om tegen te spelen: vrij rondlopen
	{
		GS->Phase = static_cast<uint8>(EFFGoalPhase::Warmup);
		Out.Empty();
		RespawnAll();
		return;
	}
	if (Phase == EFFGoalPhase::Pause)
	{
		if (Now >= DuelEnds) StartDuel();
		return;
	}
	const int32 A = Living(1), B = Living(2);
	if (Now - DuelBegan > 1.5 && (A == 0 || B == 0)) EndDuel(A > 0 ? 1 : (B > 0 ? 2 : 0), FString());
	else if (Now >= DuelEnds)
	{
		// Tijd om: de meeste overlevenden wint, bij gelijk het meeste leven
		int32 Sum[2] = { 0, 0 };
		for (const AFFCharacter* C : Alive) Sum[TeamOf(C) - 1] += 1000 + C->Health;
		EndDuel(Sum[0] == Sum[1] ? 0 : (Sum[0] > Sum[1] ? 1 : 2), TEXT("Tijd om. "));
	}
}

void AFFGoalsMode::StartDuel()
{
	AFFGoalState* GS = State();
	GS->Phase = static_cast<uint8>(EFFGoalPhase::Running);
	DuelBegan = GetWorld()->GetTimeSeconds();
	DuelEnds = DuelBegan + FFGoals::DuelTime;
	GS->RoundEndsAt = GS->GetServerWorldTimeSeconds() + FFGoals::DuelTime;
	Out.Empty();
	RespawnAll();
	News(FString::Printf(TEXT("Ronde %d: schakel het andere team uit"), GS->Team1Score + GS->Team2Score + 1), 0);
}

void AFFGoalsMode::EndDuel(uint8 Winner, const FString& Why)
{
	AFFGoalState* GS = State();
	GS->Phase = static_cast<uint8>(EFFGoalPhase::Pause);
	DuelEnds = GetWorld()->GetTimeSeconds() + FFGoals::DuelPause;
	News(Why + (Winner == 0 ? FString(TEXT("Niemand wint deze ronde")) : TEXT("Ronde voor ") + GS->GetTeamName(Winner)), Winner);
	for (const AFFCharacter* C : Alive) if (Winner != 0 && TeamOf(C) == Winner && !C->bDead) Point(C->GetPlayerState<AFFPlayerState>());
	AddPoints(Winner == 1, Winner == 2);
}

// ------------------------------------------------------------------ bots erbij en eraf

/** Genoeg bots, eerlijk verdeeld over de teams. Mensen gaan altijd voor. */
void AFFGoalsMode::BalanceBots()
{
	Bots.RemoveAll([](const TObjectPtr<AFFBotController>& B) { return !IsValid(B); });
	const int32 Humans = CountTeam(1) + CountTeam(2) - Bots.Num();
	const int32 Want = FMath::Min(BotsWanted, MaxPerTeam * 2 - Humans);
	while (Bots.Num() > Want)
	{
		const uint8 Big = CountTeam(1) >= CountTeam(2) ? 1 : 2;
		if (!DropBot(Big) && !DropBot(3 - Big)) break;
	}
	for (int32 Add = Want - Bots.Num(); Add > 0; Add--) AddBot(CountTeam(1) <= CountTeam(2) ? 1 : 2);
	const uint8 Big = CountTeam(1) > CountTeam(2) ? 1 : 2;
	if (CountTeam(Big) - CountTeam(3 - Big) >= 2 && DropBot(Big)) AddBot(3 - Big);
}

void AFFGoalsMode::AddBot(uint8 Team)
{
	static const TCHAR* Names[] = { TEXT("Daan"), TEXT("Sanne"), TEXT("Ruben"), TEXT("Noor"), TEXT("Olaf"), TEXT("Eva"), TEXT("Lars"), TEXT("Yara"),
		TEXT("Finn"), TEXT("Mila"), TEXT("Gijs"), TEXT("Tess"), TEXT("Bram"), TEXT("Pien"), TEXT("Chris"), TEXT("Kim"), TEXT("Wout"), TEXT("Fleur"),
		TEXT("Noud"), TEXT("Hanna"), TEXT("Joep"), TEXT("Zoe"), TEXT("Vera"), TEXT("Anne") };
	static const FName Guns[] = { "rifle", "rifle", "smg", "smg", "sniper", "pistol" };
	FActorSpawnParameters P;
	P.ObjectFlags |= RF_Transient;
	AFFBotController* B = GetWorld()->SpawnActor<AFFBotController>(AFFBotController::StaticClass(), FTransform::Identity, P);
	AFFPlayerState* PS = B ? B->GetPlayerState<AFFPlayerState>() : nullptr;
	if (!PS) return;
	FString Name;
	for (const TCHAR* N : Names)
	{
		const FString Full = FString(TEXT("Bot ")) + N;
		if (Bots.ContainsByPredicate([&](const TObjectPtr<AFFBotController>& O) { return O && O->PlayerState && O->PlayerState->GetPlayerName() == Full; })) continue;
		Name = Full;
		break;
	}
	PS->SetIsABot(true);
	// Unreal geeft bots geen nummer, en daar hangt hun taak in Vlaggenroof van af (nummer % 4)
	PS->SetPlayerId(100000 * Team + ++BotNr[Team - 1]);
	PS->SetPlayerName(Name.IsEmpty() ? FString::Printf(TEXT("Bot %d"), Bots.Num() + 1) : Name);
	PS->Team = Team;
	PS->WeaponId = Guns[FMath::RandHelper(UE_ARRAY_COUNT(Guns))];
	PS->Look.Skin = static_cast<uint8>(FMath::RandHelper(FFFCharacterLook::SkinColors().Num()));
	PS->Look.Camo = static_cast<uint8>(FMath::RandHelper(FFFCharacterLook::CamoSets().Num()));
	PS->Look.Headgear = static_cast<uint8>(FMath::RandHelper(4));
	Bots.Add(B);
	if (State()->WinnerTeam == 0) SpawnPlayer(B);
}

bool AFFGoalsMode::DropBot(uint8 Team)
{
	for (int32 i = Bots.Num() - 1; i >= 0; i--)
	{
		AFFBotController* B = Bots[i];
		const AFFPlayerState* PS = IsValid(B) ? B->GetPlayerState<AFFPlayerState>() : nullptr;
		if (!PS || PS->Team != Team) continue;
		if (APawn* Body = B->GetPawn()) { B->UnPossess(); Body->Destroy(); }
		Brains.Remove(B);
		Bots.RemoveAt(i);
		B->Destroy();
		return true;
	}
	return false;
}

// ------------------------------------------------------------------ bots: denken

void AFFGoalsMode::Think(AController* C, AFFCharacter* Me, double Now, float Dt)
{
	const FVector Pos = Me->GetFeet(), Eye = Me->GetPawnViewLocation();
	const uint8 Team = TeamOf(Me);
	FFGoalBrain& B = Brains.FindOrAdd(C);
	if (B.Body.Get() != Me)
	{
		B = FFGoalBrain();
		B.Body = Me;
		B.View = C->GetControlRotation();
		B.Last = Pos;
	}

	// Dichtstbijzijnde tegenstander die hij kan zien. Niet te ver: anders komt niemand het midden over.
	if (Now >= B.NextLook)
	{
		B.NextLook = Now + FMath::FRandRange(0.15, 0.25);
		AFFCharacter* Found = nullptr;
		double Near = 2600.0;
		for (AFFCharacter* O : Alive)
		{
			if (!IsUp(O) || TeamOf(O) == Team) continue;
			const double D = FVector::Dist(Pos, O->GetFeet());
			if (D < Near && !Blocked(Eye, O->GetPawnViewLocation())) { Near = D; Found = O; }
		}
		if (!Found) { B.Enemy.Reset(); B.Since = -1.0; }
		else if (B.Enemy.Get() != Found) { B.Enemy = Found; B.Since = Now; }
	}
	AFFCharacter* Foe = B.Enemy.Get();
	if (!IsUp(Foe)) Foe = nullptr;

	const FVector Way = Route(Me, B, Now);
	// In Vlaggenroof rent de helft van een team recht op de vlag af, en wie hem heeft
	// recht naar huis. Ze kijken dan vooruit en schieten niet,
	// tot ze vlak bij de drager van hun eigen vlag zijn.
	const int32 BotRole = Me->GetPlayerState() ? Me->GetPlayerState()->GetPlayerId() % 4 : 0;
	const bool bRun = Is(FFGoals::Flag) && !Way.IsNearlyZero() && (B.bBusy || ((BotRole == 1 || BotRole == 2) && !(Hunts(Me) && FVector::Dist(Pos, Goals[Team - 1]->Pos) < 1500.0)));
	if (bRun) Foe = nullptr;
	Me->bSprinting = bRun;
	FVector Move = Way;
	float Pace = bRun ? 1.f : 0.84f;
	if (Foe)
	{
		const double Dist = FVector::Dist(Pos, Foe->GetFeet());
		Aim(C, Me, Foe, B, Now, Dt);
		if (B.bBusy) Pace = 0.68f;                             // met een vermiste mee: doorlopen
		else
		{
			// Uitwijken en intussen doorlopen: zo blijft niemand aan weerszijden van een lange gang staan schieten
			if (Now > B.NextStrafe) { B.NextStrafe = Now + FMath::FRandRange(0.6, 1.6); B.Strafe = FMath::FRandRange(-1.f, 1.f); }
			Move = FRotator(0.f, B.View.Yaw, 0.f).RotateVector(FVector(0, B.Strafe, 0)) + Way * (Dist > 900.0 ? 0.9 : 0.35);
			Pace = 0.6f * FMath::Min(float(Move.Size()), 1.f);
			Move = Move.GetSafeNormal();
			if (Grid->Nearest(Pos + Move * 80.0, 50.f) < 0) { B.Strafe = -B.Strafe; Move = Way; }
		}
	}
	else if (!Way.IsNearlyZero())
	{
		B.View.Yaw = FMath::FixedTurn(B.View.Yaw, Way.Rotation().Yaw, 300.f * Dt);
		B.View.Pitch = FMath::FInterpConstantTo(float(FRotator::NormalizeAxis(B.View.Pitch)), 0.f, Dt, 60.f);
		if (Me->AmmoMag < FFWeapons::Get(Me->WeaponId).Mag / 2) Me->ServerReload();
	}
	C->SetControlRotation(B.View);
	Me->FaceRotation(B.View, Dt);

	// Vast tegen iets aan: springen, daarna een nieuwe route
	const double Flat = FVector::Dist2D(Pos, B.Last);
	B.Last = Pos;
	B.Stuck = !Move.IsNearlyZero() && Flat < 100.0 * Pace * Dt ? B.Stuck + Dt : 0.f;
	if (B.Stuck > 0.3f && B.Stuck < 0.4f) Me->Jump();
	else Me->StopJumping();
	if (B.Stuck > 1.f) { B.Stuck = 0.f; B.Until = 0.0; B.Target = FVector::ZeroVector; }
	if (!Move.IsNearlyZero()) Me->AddMovementInput(Move, Pace);
}

void AFFGoalsMode::Aim(AController* C, AFFCharacter* Me, AFFCharacter* Foe, FFGoalBrain& B, double Now, float Dt)
{
	const FVector Eye = Me->GetPawnViewLocation();
	const FVector To = Foe->GetPawnViewLocation() - FVector(0, 0, 45) - Eye;        // op de borst, niet op het hoofd
	const FRotator Want = To.Rotation();
	B.View.Yaw = FMath::FixedTurn(B.View.Yaw, Want.Yaw, 360.f * Dt);
	B.View.Pitch = Want.Pitch;
	if (Now - B.Since < 0.55 || Now < B.NextShot || FMath::Abs(FRotator::NormalizeAxis(B.View.Yaw - Want.Yaw)) > 14.0) return;
	const FFWeaponDef& D = FFWeapons::Get(Me->WeaponId);
	B.NextShot = Now + D.Interval * (D.bAuto ? FMath::FRandRange(2.5f, 5.f) : FMath::FRandRange(1.5f, 2.5f));
	if (Me->AmmoMag <= 0) { Me->ServerReload(); return; }
	const float Err = 2.f + float(To.Size() + Foe->GetVelocity().Size() * 10.0) * 0.0006f;   // bots missen expres, bij rennen meer
	const FRotator Shot(Want.Pitch + FMath::FRandRange(-Err, Err), Want.Yaw + FMath::FRandRange(-Err, Err), 0.f);
	Me->ServerFire(Eye, Shot.Vector(), false, FMath::Rand());
}

// ------------------------------------------------------------------ bots: waarheen

/** Waar moet deze bot nu meteen heen? false = niks dringends. */
bool AFFGoalsMode::Urgent(const AFFCharacter* Me, FVector& Res) const
{
	const FVector Pos = Me->GetFeet();
	const AFFPlayerState* PS = Me->GetPlayerState<AFFPlayerState>();
	if (!PS || PS->Team == 0) return false;
	if (Is(FFGoals::Rescue))
	{
		const int32 With = Followers(Me);
		const AFFGoal* Best = nullptr;
		double Near = With > 0 ? 300.0 : 600.0;
		if (With < FFGoals::MaxFollowers)
		{
			for (const TObjectPtr<AFFGoal>& G : Goals)
			{
				if (G->GetKind() != EFFGoalKind::Person || G->GetState() == EFFGoalState::Moving || (G->GetState() == EFFGoalState::Finding && G->Who != PS)) continue;
				const double D = FVector::Dist(Pos, G->Pos);
				if (D < Near && !Blocked(Me->GetPawnViewLocation(), G->Pos + FVector(0, 0, 70))) { Near = D; Best = G; }
			}
		}
		if (!Best && With == 0) return false;
		Res = Best ? FVector(Best->Pos) : Bases[PS->Team - 1].Pos;
		return true;
	}
	if (Is(FFGoals::Flag) && Goals.Num() == 2)
	{
		const AFFGoal* Own = Goals[PS->Team - 1];
		const AFFGoal* Other = Goals[2 - PS->Team];
		if (Own->GetState() == EFFGoalState::Dropped) { Res = Own->Pos; return true; }
		if (Other->Who == PS) { Res = Own->Home; return true; }
		if (Other->GetState() == EFFGoalState::Dropped || (Other->GetState() == EFFGoalState::Idle && FVector::Dist(Pos, Other->Pos) < 1600.0)) { Res = Other->Pos; return true; }
	}
	return false;
}

FVector AFFGoalsMode::Around(const FVector& P, float R) const
{
	const FVector2D O = FMath::RandPointInCircle(R);
	const int32 N = Grid->Nearest(P + FVector(O.X, O.Y, 0), 250.f);
	return N >= 0 ? Grid->Nodes[N] : P;
}

/** Vlaggenroof: achter de drager van je eigen vlag aan. Anders houden beide teams elkaars
 *  vlag vast en scoort niemand. Een op de vier blijft voor de andere vlag gaan als die er nog staat. */
bool AFFGoalsMode::Hunts(const AFFCharacter* Me) const
{
	const AFFPlayerState* PS = Me->GetPlayerState<AFFPlayerState>();
	if (!Is(FFGoals::Flag) || Goals.Num() != 2 || !PS || PS->Team == 0) return false;
	const AFFGoal* Own = Goals[PS->Team - 1];
	const AFFGoal* Other = Goals[2 - PS->Team];
	return Own->GetState() == EFFGoalState::Moving && Other->Who != PS && (PS->GetPlayerId() % 4 != 1 || Other->GetState() == EFFGoalState::Moving);
}

FVector AFFGoalsMode::Wander(const AFFCharacter* Me) const
{
	const FVector Pos = Me->GetFeet();
	const uint8 Team = TeamOf(Me);
	// Meestal zomaar door het gebouw: een bot weet niet waar de verstopplekken zijn, en jij wilt ook wat vinden
	if (Is(FFGoals::Rescue) && Spots.Num() > 0 && FMath::FRand() < 0.1f)
	{
		FVector Best = Spots[FMath::RandHelper(Spots.Num())].Pos;
		for (int32 i = 0; i < 2; i++)                          // liever een plek in de buurt
		{
			const FVector Q = Spots[FMath::RandHelper(Spots.Num())].Pos;
			if (FVector::Dist(Q, Pos) > 300.0 && FVector::Dist(Q, Pos) < FVector::Dist(Best, Pos)) Best = Q;
		}
		return Best;
	}
	if (Is(FFGoals::Flag) && Goals.Num() == 2)
	{
		if (Hunts(Me)) return Goals[Team - 1]->Pos;
		if (Me->GetPlayerState() && Me->GetPlayerState()->GetPlayerId() % 4 == 0) return Around(Bases[Team - 1].Pos, 800.f);   // een op de vier bewaakt
		const AFFGoal* Other = Goals[2 - Team];
		return Other->GetState() == EFFGoalState::Moving ? Around(Other->Pos, 500.f) : FVector(Other->Pos);
	}
	if (Is(FFGoals::Zones) && Goals.Num() > 0)
	{
		const AFFGoal* Best = Goals[0];
		double Least = MAX_dbl;
		for (const TObjectPtr<AFFGoal>& G : Goals)
		{
			double V = (FVector::Dist(G->Pos, Pos) + 600.0) * FMath::FRandRange(0.5, 1.5);
			if (G->Team == Team && G->GetState() == EFFGoalState::Idle) V *= 4.0;
			if (V < Least) { Least = V; Best = G; }
		}
		return Around(Best->Pos, 250.f);
	}
	if (Is(FFGoals::LastTeam) && FMath::RandBool())
	{
		TArray<const AFFCharacter*> Foes;
		for (const AFFCharacter* O : Alive) if (IsUp(O) && TeamOf(O) != Team) Foes.Add(O);
		if (Foes.Num() > 0) return Around(Foes[FMath::RandHelper(Foes.Num())]->GetFeet(), 400.f);
	}
	return Area.Num() > 0 ? Area[FMath::RandHelper(Area.Num())] : Grid->Nodes[FMath::RandHelper(Grid->Nodes.Num())];
}

/** Looprichting (lengte 1 of 0) langs de route naar het doel van deze bot. */
FVector AFFGoalsMode::Route(AFFCharacter* Me, FFGoalBrain& B, double Now)
{
	const FVector Pos = Me->GetFeet();
	if (Now >= B.NextUrgent)
	{
		B.NextUrgent = Now + FMath::FRandRange(0.4, 0.6);
		FVector To = FVector::ZeroVector;
		const bool bGo = Urgent(Me, To);
		if (B.bBusy && !bGo) B.Until = 0.0;
		B.bBusy = bGo;
		if (bGo && (Now >= B.Until || FVector::Dist(To, B.Target) > 100.0)) SetRoute(Me, B, To, Now + 6.0);
		const bool bHunt = Hunts(Me);
		if (bHunt != B.bHunt || (bHunt && FVector::Dist(Goals[TeamOf(Me) - 1]->Pos, B.Target) > 400.0)) B.Until = 0.0;   // de drager loopt door: route bijstellen
		B.bHunt = bHunt;
	}
	if (!B.bBusy && Now >= B.Until) SetRoute(Me, B, Wander(Me), Now + 25.0);
	while (B.At < B.Path.Num())
	{
		const FVector To = (B.Path[B.At] - Pos) * FVector(1, 1, 0);
		if (To.Size() > 40.0) return To.GetSafeNormal();
		// Aangekomen: even rondkijken
		if (++B.At >= B.Path.Num() && !B.bBusy) B.Until = Now + FMath::FRandRange(0.8, Is(FFGoals::Zones) ? 7.0 : 2.0);
	}
	return FVector::ZeroVector;
}

void AFFGoalsMode::SetRoute(const AFFCharacter* Me, FFGoalBrain& B, const FVector& To, double Until)
{
	B.Target = To;
	B.Path = Grid->Path(Me->GetFeet(), To);
	B.At = B.Path.Num() > 1 ? 1 : 0;
	B.Until = B.Path.Num() > 0 ? Until : GetWorld()->GetTimeSeconds() + 1.0;
}

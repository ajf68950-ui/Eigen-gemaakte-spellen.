#include "FFOverdriveMode.h"
#include "FFArena.h"
#include "FFArenaItem.h"
#include "FFArenaRocket.h"
#include "FFCharacter.h"
#include "FFMapBuilder.h"
#include "FFOverdrive.h"
#include "FFOverdriveState.h"
#include "FFPlayerController.h"
#include "FFPlayerState.h"
#include "FFWeapons.h"
#include "Engine/HitResult.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "GameFramework/PlayerStart.h"
#include "Kismet/GameplayStatics.h"
#include "Misc/CommandLine.h"
#include "Misc/Parse.h"

AFFOverdriveMode::AFFOverdriveMode()
{
	PrimaryActorTick.bCanEverTick = true;
	GameStateClass = AFFOverdriveState::StaticClass();
}

static int32 OdSetting(const FString& Options, const TCHAR* Option, const TCHAR* Env, int32 Fallback)
{
	FString V = UGameplayStatics::ParseOption(Options, Option);
	if (V.IsEmpty()) V = FPlatformMisc::GetEnvironmentVariable(Env);
	return V.IsEmpty() ? Fallback : FCString::Atoi(*V);
}

void AFFOverdriveMode::InitGame(const FString& MapName, const FString& Options, FString& ErrorMessage)
{
	Super::InitGame(MapName, Options, ErrorMessage);
	ScoreLimit = FMath::Max(1, OdSetting(Options, TEXT("Frags"), TEXT("LANSHOOTER_FRAG_LIMIT"), FFOD::FragLimit));
	RoundMinutes = FMath::Max(1, OdSetting(Options, TEXT("Minutes"), TEXT("LANSHOOTER_ROUND_MINUTES"), int32(FFOD::RoundMinutes)));
	BotsWanted = FMath::Clamp(OdSetting(Options, TEXT("Bots"), TEXT("LANSHOOTER_BOTS"), 0), 0, FFOD::MaxPlayers - 1);
	FFWeapons::bOverdrive = true;
	UE_LOG(LogTemp, Display, TEXT("[Overdrive] %d frags, %.0f minuten, %d bots"), ScoreLimit, RoundMinutes, BotsWanted);
}

AFFOverdriveState* AFFOverdriveMode::State() const { return GetGameState<AFFOverdriveState>(); }

// ------------------------------------------------------------------ meedoen

AFFOverdriveMode::FFighter* AFFOverdriveMode::Find(const AController* C)
{
	for (const TUniquePtr<FFighter>& F : Fighters) if (C && F->C.Get() == C) return F.Get();
	return nullptr;
}

AFFOverdriveMode::FFighter& AFFOverdriveMode::FindOrAdd(AController* C)
{
	if (FFighter* F = Find(C)) return *F;
	TUniquePtr<FFighter>& New = Fighters.Add_GetRef(MakeUnique<FFighter>());
	New->C = C;
	New->RespawnAt = 0.0;
	return *New;
}

int32 AFFOverdriveMode::Playing() const { return CountTeam(1); }

void AFFOverdriveMode::PostLogin(APlayerController* NewPlayer)
{
	Super::PostLogin(NewPlayer);
	RequestTeam(Cast<AFFPlayerController>(NewPlayer), 1);      // meteen meedoen, er zijn geen teams
#if !UE_BUILD_SHIPPING
	if (NewPlayer->IsLocalController() && FParse::Param(FCommandLine::Get(), TEXT("odtest"))) FindOrAdd(NewPlayer).bAuto = true;
#endif
}

void AFFOverdriveMode::Logout(AController* Exiting)
{
	Fighters.RemoveAll([Exiting](const TUniquePtr<FFighter>& F) { return !F->C.IsValid() || F->C.Get() == Exiting; });
	Super::Logout(Exiting);
}

/** Team 1 = meedoen, team 0 = toekijken. */
void AFFOverdriveMode::RequestTeam(AFFPlayerController* PC, uint8 Team)
{
	AFFPlayerState* PS = PC ? PC->GetPlayerState<AFFPlayerState>() : nullptr;
	if (!PS) return;
	if (Team == 0)
	{
		Super::RequestTeam(PC, 0);
		return;
	}
	if (PS->Team == 1) return;
	if (Playing() >= FFOD::MaxPlayers && !DropBot())
	{
		PC->ClientMessageNL(TEXT("De server is vol: je kijkt nu toe."));
		return;
	}
	PS->Team = 1;
	PS->ResetStats();
	FindOrAdd(PC).RespawnAt = 0.0;                             // Tick zet hem in het veld
}

void AFFOverdriveMode::RequestLoadout(AFFPlayerController* PC, FName) { RequestTeam(PC, 1); }

void AFFOverdriveMode::AddBot()
{
	static const TCHAR* Names[] = { TEXT("Bot Falk"), TEXT("Bot Mira"), TEXT("Bot Tycho"), TEXT("Bot Senna"), TEXT("Bot Bram"), TEXT("Bot Juno"),
		TEXT("Bot Ravi"), TEXT("Bot Elin"), TEXT("Bot Otis"), TEXT("Bot Vera"), TEXT("Bot Kaito"), TEXT("Bot Noor") };
	FActorSpawnParameters P;
	P.ObjectFlags |= RF_Transient;
	AFFBotController* B = GetWorld()->SpawnActor<AFFBotController>(AFFBotController::StaticClass(), FTransform::Identity, P);
	AFFPlayerState* PS = B ? B->GetPlayerState<AFFPlayerState>() : nullptr;
	if (!PS) return;
	int32 N = 0;
	for (const TUniquePtr<FFighter>& F : Fighters) N += Cast<AFFBotController>(F->C.Get()) != nullptr;
	PS->SetIsABot(true);
	PS->SetPlayerName(N < int32(UE_ARRAY_COUNT(Names)) ? FString(Names[N]) : FString::Printf(TEXT("Bot %d"), N + 1));
	PS->Team = 1;
	PS->Look.Skin = FMath::RandHelper(FFFCharacterLook::SkinColors().Num());
	PS->Look.Camo = FMath::RandHelper(FFFCharacterLook::CamoSets().Num());
	PS->Look.Headgear = FMath::RandHelper(4);
	FindOrAdd(B).bAuto = true;
}

bool AFFOverdriveMode::DropBot()
{
	for (int32 i = Fighters.Num() - 1; i >= 0; i--)
	{
		AFFBotController* B = Cast<AFFBotController>(Fighters[i]->C.Get());
		if (!B) continue;
		if (APawn* P = B->GetPawn()) { B->UnPossess(); P->Destroy(); }
		Fighters.RemoveAt(i);
		B->Destroy();
		return true;
	}
	return false;
}

void AFFOverdriveMode::SpawnPlayer(AController* C)
{
	AFFPlayerState* PS = C ? C->GetPlayerState<AFFPlayerState>() : nullptr;
	if (!PS || PS->Team == 0 || !bMapReady) return;
	if (APawn* Old = C->GetPawn()) { C->UnPossess(); Old->Destroy(); }

	// Zo ver mogelijk van anderen en liever niet in hun zicht
	FVector Best = SpawnSpots.Num() > 0 ? SpawnSpots[0] : FVector(0, 0, 100);
	double Top = -MAX_dbl;
	for (const FVector& Spot : SpawnSpots)
	{
		double Near = 4000.0, Score = FMath::FRandRange(0.0, 10.0);
		for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It)
		{
			if (It->bDead || !IsValid(*It)) continue;
			const double D = FVector::Dist(It->GetFeet(), Spot);
			Near = FMath::Min(Near, D);
			if (D < 3000.0 && !Blocked(It->GetPawnViewLocation(), Spot + FVector(0, 0, 140))) Score -= 12.0;
		}
		Score += FMath::Min(Near, 2500.0) / 100.0 - (Near < 200.0 ? 100.0 : 0.0);
		if (Score > Top) { Top = Score; Best = Spot; }
	}
	// Kijk de kant op waar de meeste ruimte is
	float Yaw = 0.f;
	double Far = -1.0;
	for (int32 i = 0; i < 8; i++)
	{
		const FVector From = Best + FVector(0, 0, 140), To = From + FRotator(0.f, i * 45.f, 0.f).Vector() * 4000.0;
		FHitResult Hit;
		const double D = GetWorld()->LineTraceSingleByChannel(Hit, From, To, ECC_Pawn, MapOnly()) ? Hit.Distance : 4000.0;
		if (D > Far) { Far = D; Yaw = i * 45.f; }
	}

	const FRotator Rot(0.f, Yaw, 0.f);
	FActorSpawnParameters P;
	P.SpawnCollisionHandlingOverride = ESpawnActorCollisionHandlingMethod::AdjustIfPossibleButAlwaysSpawn;
	P.Owner = C;
	const float Half = GetDefault<AFFCharacter>()->GetDefaultHalfHeight();
	AFFCharacter* Ch = GetWorld()->SpawnActor<AFFCharacter>(AFFCharacter::StaticClass(), FTransform(Rot, Best + FVector(0, 0, Half + 3.f)), P);
	if (!Ch) return;
	Ch->ServerInitWeapon(FFOD::WeaponOrder()[0]);
	Ch->Arena->ServerReset();
	Ch->Arena->ProtectUntil = GetWorld()->GetTimeSeconds() + FFOD::SpawnProtection;
	if (APlayerController* PC = Cast<APlayerController>(C))
	{
		PC->ChangeState(NAME_Playing);
		PC->ClientGotoState(NAME_Playing);
	}
	C->Possess(Ch);
	C->SetControlRotation(Rot);
	C->ClientSetRotation(Rot);
}

// ------------------------------------------------------------------ elke stap

void AFFOverdriveMode::Tick(float Dt)
{
	Super::Tick(Dt);
	AFFOverdriveState* GS = State();
	if (!GS) return;
	if (!bMapReady)
	{
		if (--WaitFrames > 0) return;
		BuildMapData();
		StartRound();
		return;
	}
	const double Now = GetWorld()->GetTimeSeconds(), Server = GS->GetServerWorldTimeSeconds();
	if (GS->IsPaused())
	{
		if (Server >= GS->PauseUntil) StartRound();
		return;
	}
	if (!GS->bSudden && Server >= GS->RoundEndsAt) TimeUp();
	Fighters.RemoveAll([](const TUniquePtr<FFighter>& F) { return !F->C.IsValid(); });

	for (int32 i = 0; i < Fighters.Num() && !GS->IsPaused(); i++)
	{
		FFighter& F = *Fighters[i];
		AController* C = F.C.Get();
		const AFFPlayerState* PS = C ? C->GetPlayerState<AFFPlayerState>() : nullptr;
		if (!PS || PS->Team == 0) continue;
		AFFCharacter* Ch = Cast<AFFCharacter>(C->GetPawn());
		if (!Ch || Ch->bDead)
		{
			if (Now >= F.RespawnAt) SpawnPlayer(C);
			continue;
		}
		if (Ch->GetActorLocation().Z < -2500.0) { Kill(Ch, C, NAME_None, false); continue; }
		TickStatus(Ch, Now, Dt);
		if (F.bAuto && Grid) F.Brain.Think(this, C, Ch, Now, Dt);
	}
	if (!GS->IsPaused()) TickItems(Now);
}

void AFFOverdriveMode::TickStatus(AFFCharacter* C, double Now, float Dt)
{
	UFFArena* A = C->Arena;
	uint8 Flags = 0;
	const double Server = State()->GetServerWorldTimeSeconds();
	for (int32 k = 0; k < FFOD::PowerCount; k++) if (A->PowerUntil[k] > Server) Flags |= 1 << k;
	A->SetPowerFlags(Flags);
	const bool bRegen = A->Has(FFOD::Regen);
	if (Now >= A->NextDecay)
	{
		A->NextDecay = Now + 1.0;
		if (C->Health > FFOD::SoftMax && !bRegen) C->Health--;
		if (A->Armor > FFOD::SoftMax) A->Armor--;
	}
	if (bRegen && C->Health < FFOD::HardMax)
	{
		A->RegenRest += FFOD::RegenPerSec * Dt;
		const int32 Add = FMath::FloorToInt32(A->RegenRest);
		A->RegenRest -= Add;
		C->Health = FMath::Min(FFOD::HardMax, C->Health + Add);
	}
}

// ------------------------------------------------------------------ plekken in de map

FCollisionQueryParams AFFOverdriveMode::MapOnly() const
{
	FCollisionQueryParams Q(SCENE_QUERY_STAT(FFOverdrive), true);
	for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It) Q.AddIgnoredActor(*It);
	return Q;
}

bool AFFOverdriveMode::Blocked(const FVector& A, const FVector& B) const
{
	return GetWorld()->LineTraceTestByChannel(A, B, ECC_Pawn, MapOnly());
}

/**
 * Eigen plekken: zet in het level een Actor (bijvoorbeeld Target Point) met de tags
 * "Pickup" en een soort uit FFOD::Items ("rocket", "mega"...) of "powerup".
 * Zijn die er niet, dan verdeelt de server alles zelf over de map.
 */
void AFFOverdriveMode::BuildMapData()
{
	const double T0 = FPlatformTime::Seconds();
	TArray<FVector> Seeds;
	for (const TCHAR* Tag : { TEXT("Team1"), TEXT("Team2") })
	{
		for (const APlayerStart* S : AFFMapBuilder::FindStarts(GetWorld(), FName(Tag))) Seeds.Add(S->GetActorLocation());
	}
	if (Seeds.Num() == 0) for (uint8 Team = 1; Team <= 2; Team++) for (const FTransform& T : AFFMapBuilder::GetSpawns(Team)) Seeds.Add(T.GetLocation());
	Grid = FFNavGrid::Build(GetWorld(), Seeds);
	bMapReady = true;

	for (TActorIterator<AActor> It(GetWorld()); It; ++It)
	{
		if (!It->ActorHasTag("Pickup")) continue;
		FName Kind("powerup");
		for (const FName& Tag : It->Tags) if (FFOD::FindItem(Tag)) Kind = Tag;
		FHitResult Hit;
		const FVector From = It->GetActorLocation() + FVector(0, 0, 50);
		const bool bFloor = GetWorld()->LineTraceSingleByChannel(Hit, From, From - FVector(0, 0, 400), ECC_Pawn, MapOnly());
		AddItem(Kind, bFloor ? Hit.ImpactPoint : It->GetActorLocation());
	}
	if (Grid)
	{
		if (Items.Num() == 0)
		{
			const TArray<FVector> Spots = OpenSpots(3);
			const TArray<FVector> Order = Spread(Spots, FMath::Clamp(Spots.Num() * 3 / 100, 32, 44), 350.0);
			static const FName Major[] = { "powerup", "powerup", "rocket", "mega", "armor_heavy", "sniper", "shotgun", "rifle", "smg", "armor", "health_big", "rocket", "ammo", "shotgun" };
			static const FName Minor[] = { "health", "ammo", "shard", "health_big", "rifle", "shard", "ammo", "smg", "health", "armor" };
			constexpr int32 NMajor = UE_ARRAY_COUNT(Major), NMinor = UE_ARRAY_COUNT(Minor);
			for (int32 i = 0; i < Order.Num(); i++) AddItem(i < NMajor ? Major[i] : Minor[(i - NMajor) % NMinor], Order[i]);
		}
		SpawnSpots = Spread(OpenSpots(2), 32, 300.0);
	}
	else UE_LOG(LogTemp, Warning, TEXT("[Overdrive] geen loopbare vloer gevonden"));
	if (SpawnSpots.Num() == 0) SpawnSpots = Seeds;
	UE_LOG(LogTemp, Display, TEXT("[Overdrive] %d loopbare plekken, %d oppakplekken, %d spawnplekken (%.0f ms)"),
		Grid ? Grid->Nodes.Num() : 0, Items.Num(), SpawnSpots.Num(), (FPlatformTime::Seconds() - T0) * 1000.0);
	for (int32 i = 0; i < BotsWanted; i++) AddBot();
}

/** Open plekken waar gespeeld wordt. Heeft de map binnenruimtes, dan telt buiten alleen mee vlak bij het gebouw. */
TArray<FVector> AFFOverdriveMode::OpenSpots(int32 Every) const
{
	TArray<FVector> In, Out;
	for (int32 i = 0; i < Grid->Nodes.Num(); i += Every) if (Grid->Openness[i] == 8) (Grid->Indoor[i] ? In : Out).Add(Grid->Nodes[i]);
	if (In.Num() * Every < 400) { In.Append(Out); return In; }
	const auto Block = [](const FVector& P) { return FIntPoint(FMath::RoundToInt32(P.X / 600.0), FMath::RoundToInt32(P.Y / 600.0)); };
	TSet<FIntPoint> Near;
	for (const FVector& P : In) Near.Add(Block(P));
	for (const FVector& P : Out) if (Near.Contains(Block(P))) In.Add(P);
	return In;
}

/** Kiest er tot Count, steeds de plek die het verst van alle gekozen plekken ligt. */
TArray<FVector> AFFOverdriveMode::Spread(const TArray<FVector>& From, int32 Count, double MinDist)
{
	TArray<FVector> Out;
	if (From.Num() == 0) return Out;
	FVector Center = FVector::ZeroVector;
	for (const FVector& P : From) Center += P;
	Center /= From.Num();
	int32 Pick = 0;
	for (int32 i = 0; i < From.Num(); i++) if (FVector::DistSquared(From[i], Center) < FVector::DistSquared(From[Pick], Center)) Pick = i;
	TArray<double> Dist;
	Dist.Init(MAX_dbl, From.Num());
	while (Out.Num() < Count)
	{
		const FVector At = From[Pick];
		Out.Add(At);
		Pick = 0;
		for (int32 i = 0; i < From.Num(); i++)
		{
			Dist[i] = FMath::Min(Dist[i], FVector::DistSquared(From[i], At));
			if (Dist[i] > Dist[Pick]) Pick = i;
		}
		if (Dist[Pick] < MinDist * MinDist) break;
	}
	return Out;
}

AFFArenaItem* AFFOverdriveMode::AddItem(FName Kind, const FVector& At)
{
	AFFArenaItem* I = GetWorld()->SpawnActor<AFFArenaItem>(AFFArenaItem::StaticClass(), FTransform(At));
	if (!I) return nullptr;
	I->bRandom = Kind == "powerup";
	I->Kind = I->bRandom ? FFOD::PowerId(0) : Kind;
	Items.Add(I);
	return I;
}

void AFFOverdriveMode::ResetItem(AFFArenaItem* I)
{
	const FFODItem* Def = FFOD::FindItem(I->Kind);
	const bool bPower = I->bRandom || (Def && Def->Power >= 0);
	I->RespawnAt = bPower ? GetWorld()->GetTimeSeconds() + FFOD::PowerFirst : 0.0;
	I->ServerSet(I->Kind, !bPower);
}

// ------------------------------------------------------------------ oppakken

void AFFOverdriveMode::TickItems(double Now)
{
	TArray<AFFCharacter*> Alive;
	for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It) if (!It->bDead && IsValid(*It) && It->Controller) Alive.Add(*It);
	for (int32 n = Items.Num() - 1; n >= 0; n--)
	{
		AFFArenaItem* I = Items[n];
		if (!IsValid(I) || (I->ExpireAt > 0.0 && Now >= I->ExpireAt))
		{
			if (IsValid(I)) I->Destroy();
			Items.RemoveAt(n);
			continue;
		}
		if (!I->bActive)
		{
			if (Now < I->RespawnAt) continue;
			FName Kind = I->Kind;
			if (I->bRandom)
			{
				// Liever niet dezelfde powerup als er al een ligt
				for (int32 Try = 0; Try < 5; Try++)
				{
					Kind = FFOD::PowerId(FMath::RandHelper(FFOD::PowerCount));
					if (!Items.ContainsByPredicate([&](const AFFArenaItem* O) { return O && O != I && O->bActive && O->Kind == Kind; })) break;
				}
			}
			I->ServerSet(Kind, true);
			const FFODItem* Def = FFOD::FindItem(Kind);
			if (Def && Def->Power >= 0) TellAll(Def->Name + TEXT(" ligt klaar!"), "power_up", Kind);
		}
		for (AFFCharacter* C : Alive)
		{
			const FVector D = C->GetFeet() - I->GetActorLocation();
			if (D.SizeSquared2D() > FMath::Square(95.0) || D.Z > 140.0 || D.Z < -160.0 || !Take(C, I)) continue;
			if (AFFPlayerController* PC = Cast<AFFPlayerController>(C->Controller)) PC->ClientOverdrive(FString(), "pick", I->Kind);
			if (I->ExpireAt > 0.0)
			{
				I->Destroy();
				Items.RemoveAt(n);
			}
			else
			{
				I->RespawnAt = Now + FFOD::FindItem(I->Kind)->Respawn;
				I->ServerSet(I->Kind, false);
			}
			break;
		}
	}
}

bool AFFOverdriveMode::Take(AFFCharacter* C, AFFArenaItem* I)
{
	UFFArena* A = C->Arena;
	const FFODItem* Def = FFOD::FindItem(I->Kind);
	if (!Def) return false;
	const bool bDropped = I->ExpireAt > 0.0;
	if (Def->Power >= 0)
	{
		const float Server = State()->GetServerWorldTimeSeconds();
		A->PowerUntil[Def->Power] = FMath::Max(A->PowerUntil[Def->Power], Server) + (bDropped ? I->DropPower : FFOD::PowerTime);
		TellAll(FString::Printf(TEXT("%s heeft %s!"), *C->GetPlayerState()->GetPlayerName(), *Def->Name), "power_taken", I->Kind);
		return true;
	}
	if (Def->bWeapon)
	{
		const FFWeaponDef& W = FFWeapons::Get(I->Kind);
		int32& Have = A->Ammo[FFOD::WeaponSlot(I->Kind)];
		if (Have >= W.Reserve) return false;
		Have = FMath::Min(W.Reserve, FMath::Max(Have, 0) + (bDropped ? I->DropAmmo : W.Mag));
		return true;
	}
	if (I->Kind == "ammo")
	{
		bool bGot = false;
		for (int32 S = 1; S < FFOD::WeaponCount; S++)
		{
			const FFWeaponDef& W = FFWeapons::Get(FFOD::WeaponOrder()[S]);
			if (A->Ammo[S] < 0 || A->Ammo[S] >= W.Reserve) continue;
			A->Ammo[S] = FMath::Min(W.Reserve, A->Ammo[S] + FMath::CeilToInt32(W.Mag * 0.6f));
			bGot = true;
		}
		return bGot;
	}
	const bool bArmor = I->Kind == "shard" || I->Kind == "armor" || I->Kind == "armor_heavy";
	int32& Value = bArmor ? A->Armor : C->Health;
	const int32 Max = bArmor || I->Kind == "mega" ? FFOD::HardMax : FFOD::SoftMax;
	if (Value >= Max) return false;
	Value = FMath::Min(Max, Value + Def->Amount);
	return true;
}

/** Bij uitschakelen: huidig wapen en lopende powerups blijven even liggen. */
void AFFOverdriveMode::Drop(AFFCharacter* C)
{
	FHitResult Hit;
	const FVector From = C->GetFeet() + FVector(0, 0, 80);
	if (!GetWorld()->LineTraceSingleByChannel(Hit, From, From - FVector(0, 0, 3000), ECC_Pawn, MapOnly())) return;
	const double Until = GetWorld()->GetTimeSeconds() + 20.0;
	const auto Put = [&](FName Kind, const FVector& At, int32 Ammo, float Power)
	{
		if (AFFArenaItem* I = AddItem(Kind, At))
		{
			I->ExpireAt = Until;
			I->DropAmmo = Ammo;
			I->DropPower = Power;
			I->ServerSet(Kind, true);
		}
	};
	const int32 S = FFOD::WeaponSlot(C->WeaponId);
	if (S > 0 && C->Arena->Ammo[S] > 0) Put(C->WeaponId, Hit.ImpactPoint, FMath::Max(1, C->Arena->Ammo[S] / 2), 0.f);
	int32 Side = 0;
	for (int32 k = 0; k < FFOD::PowerCount; k++)
	{
		const float Left = C->Arena->PowerLeft(k);
		if (Left > 3.f) Put(FFOD::PowerId(k), Hit.ImpactPoint + FRotator(0.f, 72.f * Side++, 0.f).Vector() * 50.0, 0, Left);
	}
}

// ------------------------------------------------------------------ schieten

bool AFFOverdriveMode::SwitchWeapon(AFFCharacter* Me, FName Weapon)
{
	if (!Me || Me->bDead || !Me->Arena->Owns(FFOD::WeaponSlot(Weapon))) return false;
	if (Me->WeaponId == Weapon) return true;
	const double Now = GetWorld()->GetTimeSeconds();
	Me->WeaponId = Weapon;
	Me->Arena->NextFire = Now + FMath::Clamp(Me->Arena->NextFire - Now, FFOD::SwitchTime * 0.7, 0.5);
	return true;
}

void AFFOverdriveMode::Shoot(AFFCharacter* Me, FName Weapon, FVector Start, FRotator Rot, bool bAim)
{
	if (!Me || Me->bDead || !Me->Controller || State()->IsPaused() || Rot.ContainsNaN() || Start.ContainsNaN() || !SwitchWeapon(Me, Weapon)) return;
	UFFArena* A = Me->Arena;
	const int32 S = FFOD::WeaponSlot(Weapon);
	const FFWeaponDef& D = FFWeapons::Get(Weapon);
	const double Now = GetWorld()->GetTimeSeconds();
	const double Wait = D.Interval / (A->Has(FFOD::Turbo) ? FFOD::TurboFire : 1.f);
	if (A->Ammo[S] <= 0 || Now < A->NextFire - Wait * 0.35) return;          // te snel = weggooien
	if (S > 0) A->Ammo[S]--;
	A->NextFire = FMath::Max(Now, A->NextFire) + Wait;
	A->ProtectUntil = 0.0;
	const FVector Eye = Me->GetPawnViewLocation();
	if (FVector::Dist(Eye, Start) > 200.0 || Blocked(Eye, Start)) Start = Eye;
	const FVector Fwd = Rot.Vector();
	const bool bTriple = A->Has(FFOD::Triple);

	if (Weapon == "rocket")
	{
		AFFArenaRocket* R = GetWorld()->SpawnActorDeferred<AFFArenaRocket>(AFFArenaRocket::StaticClass(), FTransform(Fwd.Rotation(), Start));
		if (!R) return;
		R->Vel = Fwd * FFOD::RocketSpeed;
		R->Shooter = Me->Controller;
		R->ShooterPawn = Me;
		R->bTriple = bTriple;
		R->DieAt = Now + 6.0;
		R->FinishSpawning(FTransform(Fwd.Rotation(), Start));
		A->MulticastShots(Weapon, {});
		return;
	}

	// Terug naar wat de schutter zag: zijn ping plus het gladstrijken van de beweging
	double Back = 0.0;
	if (!Me->Controller->IsLocalController())
	{
		const APlayerState* PS = Me->GetPlayerState();
		Back = FMath::Min(0.25, (PS ? PS->GetPingInMilliseconds() / 1000.0 : 0.0) + 0.03);
	}
	struct FHurt { float Amount = 0.f; bool bHead = false; };
	TMap<AFFCharacter*, FHurt> Hits;
	TArray<FVector_NetQuantize> Ends;
	const float Range = D.Range * 100.f, Cone = FMath::DegreesToRadians((bAim ? D.SpreadAim : D.SpreadHip) * 0.5f);
	const FCollisionQueryParams Q = MapOnly();
	const int32 Count = Weapon == "shotgun" ? FFOD::Pellets : 1;
	for (int32 i = 0; i < Count; i++)
	{
		const FVector Dir = FMath::VRandCone(Fwd, Cone);
		FHitResult Hit;
		float Best = GetWorld()->LineTraceSingleByChannel(Hit, Start, Start + Dir * Range, ECC_Pawn, Q) ? Hit.Distance : Range;
		AFFCharacter* Victim = nullptr;
		bool bHead = false;
		for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It)
		{
			float Dist; bool bThisHead;
			if (*It == Me || It->bDead) continue;
			const FVector Feet = Back > 0.0 ? It->Arena->FeetAt(Now - Back) : It->GetFeet();
			if (!It->GetPose().RayHits(Start, Dir, Feet, Dist, bThisHead) || Dist >= Best) continue;
			Best = Dist; Victim = *It; bHead = bThisHead;
		}
		Ends.Add(Start + Dir * Best);
		if (Victim)
		{
			FHurt& H = Hits.FindOrAdd(Victim);
			H.Amount += FFWeapons::DamageAt(Weapon, Best / 100.f, bHead);
			H.bHead |= bHead;
		}
	}
	A->MulticastShots(Weapon, Ends);
	AController* C = Me->Controller;
	for (const TPair<AFFCharacter*, FHurt>& H : Hits) Damage(H.Key, C, H.Value.Amount, H.Value.bHead, Weapon, bTriple);
}

void AFFOverdriveMode::StepRocket(AFFArenaRocket* R, float Dt)
{
	const FVector Pos = R->GetActorLocation(), Dir = FVector(R->Vel).GetSafeNormal();
	float Step = FFOD::RocketSpeed * Dt;
	bool bBoom = GetWorld()->GetTimeSeconds() >= R->DieAt;
	AFFCharacter* Direct = nullptr;
	FHitResult Hit;
	if (GetWorld()->LineTraceSingleByChannel(Hit, Pos, Pos + Dir * (Step + 5.f), ECC_Pawn, MapOnly()))
	{
		Step = FMath::Max(0.f, Hit.Distance - 5.f);
		bBoom = true;
	}
	for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It)
	{
		float Dist; bool bHead;
		if (*It == R->ShooterPawn.Get() || It->bDead || !It->GetPose().RayHits(Pos, Dir, It->GetFeet(), Dist, bHead) || Dist > Step) continue;
		Step = Dist; Direct = *It; bBoom = true;
	}
	R->SetActorLocation(Pos + Dir * Step);
	if (bBoom) Explode(R, Direct, Dir);
}

void AFFOverdriveMode::Explode(AFFArenaRocket* R, AFFCharacter* Direct, const FVector& Dir)
{
	const FVector At = R->GetActorLocation();
	AController* Shooter = R->Shooter.Get();
	const bool bTriple = R->bTriple;
	R->Destroy();
	if (State()->IsPaused()) return;
	State()->MulticastBoom(At);
	const float Full = FFWeapons::Get("rocket").Damage;
	TArray<AFFCharacter*> Near;
	for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It) if (!It->bDead && IsValid(*It)) Near.Add(*It);
	for (AFFCharacter* C : Near)
	{
		const FVector Feet = C->GetFeet(), Close = Feet + FVector(0, 0, FMath::Clamp(At.Z - Feet.Z, 10.0, 160.0));
		const float Dist = C == Direct ? 0.f : FMath::Max(0.0, FVector::Dist(Close, At) - 35.0);
		if (Dist > FFOD::SplashRadius) continue;
		if (C != Direct && Blocked(At, Close) && Blocked(At, C->GetPawnViewLocation())) continue;   // veilig achter een muur
		const float F = 1.f - Dist / FFOD::SplashRadius;
		const FVector Away = C == Direct ? Dir + FVector(0, 0, 0.4) : (Feet + FVector(0, 0, 95) - At).GetSafeNormal();
		const FVector Push = (Away.GetSafeNormal() + FVector(0, 0, 0.25)).GetSafeNormal() * FFOD::Knockback * FMath::Lerp(0.4f, 1.f, F);
		C->LaunchCharacter(Push, false, false);
		C->GetCharacterMovement()->ForceClientAdjustment();
		Damage(C, Shooter, Full * (C == Direct ? 1.f : FMath::Lerp(0.15f, 0.9f, F)), false, "rocket", bTriple);
		if (State()->IsPaused()) return;
	}
}

void AFFOverdriveMode::Damage(AFFCharacter* V, AController* Attacker, float Amount, bool bHead, FName Weapon, bool bTriple)
{
	if (!IsValid(V) || V->bDead || State()->IsPaused()) return;
	UFFArena* A = V->Arena;
	AController* VC = V->Controller;
	const bool bSelf = !Attacker || Attacker == VC;
	if (!bSelf && GetWorld()->GetTimeSeconds() < A->ProtectUntil) return;
	if (bTriple) Amount *= FFOD::TripleMult;
	if (bSelf) Amount *= FFOD::SelfDamage;
	if (A->Has(FFOD::Shield)) Amount *= FFOD::ShieldMult;
	const int32 Total = FMath::Max(1, FMath::RoundToInt32(Amount));
	const int32 Absorbed = FMath::Min(A->Armor, FMath::CeilToInt32(Total * FFOD::ArmorAbsorb));
	A->Armor -= Absorbed;
	const int32 Real = FMath::Min(Total - Absorbed, V->Health);
	V->Health -= Real;
	if (AFFPlayerState* PS = V->GetPlayerState<AFFPlayerState>()) PS->DamageTaken += Real;
	V->ClientGotHit();
	if (!bSelf)
	{
		if (AFFPlayerState* PS = Attacker->GetPlayerState<AFFPlayerState>())
		{
			PS->DamageDealt += Real;
			if (bHead) PS->Headshots++;
		}
		if (AFFCharacter* AC = Cast<AFFCharacter>(Attacker->GetPawn())) AC->ClientHitConfirm(bHead);
	}
	if (V->Health <= 0) Kill(V, bSelf ? VC : Attacker, Weapon, bHead);
}

// ------------------------------------------------------------------ frags en rondes

void AFFOverdriveMode::Kill(AFFCharacter* V, AController* Killer, FName Weapon, bool bHead)
{
	AController* VC = V->Controller;
	Drop(V);
	V->Health = 0;
	V->Arena->ServerReset();
	V->bDead = true;
	V->OnRep_Dead();
	V->ForceNetUpdate();
	FFighter* VF = Find(VC);
	if (VF) { VF->RespawnAt = GetWorld()->GetTimeSeconds() + FFOD::RespawnTime; VF->Streak = 0; }

	AFFPlayerState* VPS = VC ? VC->GetPlayerState<AFFPlayerState>() : nullptr;
	AFFPlayerState* KPS = Killer ? Killer->GetPlayerState<AFFPlayerState>() : nullptr;
	if (VPS) VPS->Deaths++;
	if (KPS && KPS != VPS)
	{
		KPS->Kills++;
		KPS->SetScore(KPS->Kills);
		if (FFighter* KF = Find(Killer)) Medals(*KF, VPS ? VPS->GetPlayerName() : FString());
	}
	else if (VPS)
	{
		VPS->Kills--;                                          // jezelf uitschakelen kost een frag
		VPS->SetScore(VPS->Kills);
	}
	FFFKillEvent E;
	E.Killer = KPS && KPS != VPS ? KPS->GetPlayerName() : FString();
	E.Victim = VPS ? VPS->GetPlayerName() : FString(TEXT("?"));
	E.Weapon = Weapon;
	E.bHeadshot = bHead;
	State()->MulticastKill(E);
	CheckScore();
}

void AFFOverdriveMode::Medals(FFighter& K, const FString& Victim)
{
	const double Now = GetWorld()->GetTimeSeconds();
	K.Streak++;
	K.Multi = Now - K.LastFrag < 3.0 ? K.Multi + 1 : 1;
	K.LastFrag = Now;
	FString Medal;
	if (!bFirstFrag) Medal = TEXT("Eerste frag!");
	bFirstFrag = true;
	if (K.Streak == 5) Medal = TEXT("5 op rij: op dreef!");
	if (K.Streak == 10) Medal = TEXT("10 op rij: niet te stoppen!");
	if (K.Streak == 15) Medal = TEXT("15 op rij: overdrive!");
	if (K.Multi == 2) Medal = TEXT("Dubbelslag!");
	else if (K.Multi == 3) Medal = TEXT("Driedubbel!");
	else if (K.Multi > 3) Medal = FString::Printf(TEXT("%dx: slachting!"), K.Multi);
	Tell(K.C.Get(), Medal.IsEmpty() ? TEXT("Frag: ") + Victim : Medal, Medal.IsEmpty() ? FName("frag") : FName("medal"));
}

void AFFOverdriveMode::CheckScore()
{
	const TArray<AFFPlayerState*> R = State()->Ranking();
	if (R.Num() == 0) return;
	const int32 Top = R[0]->Kills;
	const bool bAlone = R.Num() == 1 || Top > R[1]->Kills;
	AController* First = Cast<AController>(R[0]->GetOwner());
	if (bAlone && Top > 0 && Leader.Get() != First)
	{
		if (Leader.IsValid()) Tell(Leader.Get(), TEXT("Je bent de koppositie kwijt"), "behind");
		Leader = First;
		if (Top > 1) Tell(First, TEXT("Je staat voor!"), "lead");
	}
	if (Top >= ScoreLimit || (State()->bSudden && bAlone)) FinishRound();
	else if (ScoreLimit > 3 && Top == ScoreLimit - 1 && !bOneToGo)
	{
		bOneToGo = true;
		TellAll(R[0]->GetPlayerName() + TEXT(" heeft nog 1 frag nodig!"), "lead");
	}
}

void AFFOverdriveMode::TimeUp()
{
	const TArray<AFFPlayerState*> R = State()->Ranking();
	if (R.Num() > 1 && R[0]->Kills > 0 && R[0]->Kills == R[1]->Kills)
	{
		State()->bSudden = true;
		TellAll(TEXT("Gelijke stand: de volgende frag wint!"), "lead");
	}
	else FinishRound();
}

void AFFOverdriveMode::FinishRound()
{
	State()->PauseUntil = State()->GetServerWorldTimeSeconds() + FFOD::RoundPause;
	const TArray<AFFPlayerState*> R = State()->Ranking();
	UE_LOG(LogTemp, Display, TEXT("[Overdrive] ronde klaar, winnaar: %s"), R.Num() > 0 ? *R[0]->GetPlayerName() : TEXT("niemand"));
}

void AFFOverdriveMode::StartRound()
{
	AFFOverdriveState* GS = State();
	if (!GS || !bMapReady) return;                             // Tick begint zodra de map er is
	GS->PauseUntil = 0.f;
	GS->bSudden = false;
	GS->ScoreLimit = ScoreLimit;
	GS->RoundEndsAt = GS->GetServerWorldTimeSeconds() + RoundMinutes * 60.f;
	bFirstFrag = bOneToGo = false;
	Leader.Reset();
	for (TActorIterator<AFFArenaRocket> It(GetWorld()); It; ++It) It->Destroy();
	for (int32 i = Items.Num() - 1; i >= 0; i--)
	{
		if (IsValid(Items[i]) && Items[i]->ExpireAt <= 0.0) { ResetItem(Items[i]); continue; }
		if (IsValid(Items[i])) Items[i]->Destroy();
		Items.RemoveAt(i);
	}
	for (APlayerState* P : GS->PlayerArray) if (AFFPlayerState* F = Cast<AFFPlayerState>(P)) F->ResetStats();
	for (const TUniquePtr<FFighter>& F : Fighters)
	{
		F->Streak = F->Multi = 0;
		F->RespawnAt = 0.0;
		AController* C = F->C.Get();
		if (C && Cast<AFFCharacter>(C->GetPawn())) SpawnPlayer(C);   // de rest komt vanzelf in Tick
	}
}

void AFFOverdriveMode::Tell(AController* C, const FString& Text, FName Kind, FName Item)
{
	if (AFFPlayerController* PC = Cast<AFFPlayerController>(C)) PC->ClientOverdrive(Text, Kind, Item);
}

void AFFOverdriveMode::TellAll(const FString& Text, FName Kind, FName Item)
{
	for (FConstPlayerControllerIterator It = GetWorld()->GetPlayerControllerIterator(); It; ++It) Tell(It->Get(), Text, Kind, Item);
}

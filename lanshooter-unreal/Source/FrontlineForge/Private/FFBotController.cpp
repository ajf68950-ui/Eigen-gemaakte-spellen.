#include "FFBotController.h"
#include "FFArena.h"
#include "FFArenaItem.h"
#include "FFCharacter.h"
#include "FFMovement.h"
#include "FFNavGrid.h"
#include "FFOverdriveMode.h"
#include "Engine/World.h"
#include "EngineUtils.h"

void AFFBotController::PostInitializeComponents()
{
	Super::PostInitializeComponents();
	if (IsValid(this) && GetWorld() && GetNetMode() != NM_Client) InitPlayerState();
}

void FFBotBrain::Think(AFFOverdriveMode* Mode, AController* C, AFFCharacter* Me, double Now, float Dt)
{
	const FVector Pos = Me->GetFeet(), Eye = Me->GetPawnViewLocation();
	if (Body.Get() != Me)
	{
		*this = FFBotBrain();
		Body = Me;
		View = C->GetControlRotation();
		Last = Pos;
	}

	// Dichtstbijzijnde tegenstander die hij kan zien (6x per seconde is genoeg)
	if (Now >= NextLook)
	{
		NextLook = Now + FMath::FRandRange(0.12, 0.2);
		AFFCharacter* Found = nullptr;
		double Best = 4500.0;
		for (TActorIterator<AFFCharacter> It(Me->GetWorld()); It; ++It)
		{
			if (*It == Me || It->bDead) continue;
			const double D = FVector::Dist(Pos, It->GetFeet());
			if (D > Best || (It->Arena->Has(FFOD::Ghost) && D > 500.0) || Mode->Blocked(Eye, It->GetPawnViewLocation())) continue;
			Found = *It;
			Best = D;
		}
		bVisible = Found != nullptr;
		if (Found)
		{
			if (Enemy.Get() != Found || Since < 0.0) { Enemy = Found; Since = Now; }
			SeenAt = Now;
		}
		else if (Now - SeenAt > 1.5) { Enemy.Reset(); Since = -1.0; }
	}
	AFFCharacter* Foe = Enemy.Get();
	if (Foe && Foe->bDead) Foe = nullptr;
	if (!Foe) bVisible = false;

	// Waarheen? Spullen die hij nodig heeft en dichtbij liggen, anders ergens heen.
	if (Now >= NextThink || (Path.Num() > 0 && At >= Path.Num()))
	{
		NextThink = Now + FMath::FRandRange(3.0, 6.0);
		Path = Mode->Nav()->Path(Pos, Goal(Mode, Me, Foe, Now));
		At = Path.Num() > 1 ? 1 : 0;
	}
	FVector Move = FVector::ZeroVector;
	for (; At < Path.Num(); At++)
	{
		const FVector To = (Path[At] - Pos) * FVector(1, 1, 0);
		if (To.Size() > 45.0) { Move = To.GetSafeNormal(); break; }
	}

	if (Foe && bVisible)
	{
		Move = Fight(Mode, Me, Foe, Move, Now, Dt);
		if (!IsValid(Me) || Me->bDead) return;     // eigen raket
	}
	else if (!Move.IsNearlyZero())
	{
		View.Yaw = FMath::FixedTurn(View.Yaw, Move.Rotation().Yaw, 370.f * Dt);
		View.Pitch = FMath::FInterpConstantTo(View.Pitch, 0.f, Dt, 115.f);
	}
	C->SetControlRotation(View);
	Me->FaceRotation(View, Dt);

	// Vast tegen iets aan: springen, daarna een nieuwe route
	const double Flat = FVector::Dist2D(Pos, Last);
	Last = Pos;
	Stuck = !Move.IsNearlyZero() && Flat < 120.0 * Dt ? Stuck + Dt : 0.f;
	if (UFFMovement* M = Cast<UFFMovement>(Me->GetCharacterMovement())) M->bHoldJump = Stuck > 0.25f && Stuck < 0.35f;
	if (Stuck > 0.9f) { Stuck = 0.f; NextThink = 0.0; }
	if (!Move.IsNearlyZero()) Me->AddMovementInput(Move, 0.82f);   // iets langzamer dan een speler
}

FVector FFBotBrain::Fight(AFFOverdriveMode* Mode, AFFCharacter* Me, AFFCharacter* Foe, FVector Move, double Now, float Dt)
{
	const FVector Eye = Me->GetPawnViewLocation(), Vel = Foe->GetVelocity() * FVector(1, 1, 0);
	const float Dist = FVector::Dist(Me->GetFeet(), Foe->GetFeet());
	Mode->SwitchWeapon(Me, BestWeapon(Me, Dist));
	const bool bRocket = Me->WeaponId == "rocket";
	FVector Target = Foe->GetPawnViewLocation() - FVector(0, 0, 35);
	if (bRocket)
	{
		// Voorspellen en op de voeten mikken
		const FVector Lead = Foe->GetFeet() + Vel * (Dist / FFOD::RocketSpeed * 0.7) + FVector(0, 0, 25);
		if (!Mode->Blocked(Eye, Lead)) Target = Lead;
	}
	const FRotator Want = (Target - Eye).Rotation();
	View.Yaw = FMath::FixedTurn(View.Yaw, Want.Yaw, 420.f * Dt);
	View.Pitch = Want.Pitch;
	const bool bFacing = FMath::Abs(FRotator::NormalizeAxis(View.Yaw - Want.Yaw)) < 11.0;
	if (bFacing && !(bRocket && Dist < 300.f) && Now - Since > 0.4 && Now >= NextShot)
	{
		const float Err = 1.1f + FMath::Min(Vel.Size() / 100.0, 9.0) * 0.22;   // bots missen expres
		NextShot = Now + FFWeapons::Get(Me->WeaponId).Interval * FMath::FRandRange(1.1f, 1.7f);
		Mode->Shoot(Me, Me->WeaponId, Eye, FRotator(Want.Pitch + FMath::FRandRange(-Err, Err), Want.Yaw + FMath::FRandRange(-Err, Err), 0.f), false);
		if (!IsValid(Me) || Me->bDead) return Move;
	}
	if (Now > NextStrafe)
	{
		NextStrafe = Now + FMath::FRandRange(0.4, 1.1);
		Strafe = FMath::RandBool() ? 1.f : -1.f;
	}
	if (Move.IsNearlyZero() || Dist < 900.f)
	{
		FVector Side = FRotator(0.f, View.Yaw, 0.f).RotateVector(FVector(Dist > 700.f ? 0.4f : -0.2f, Strafe, 0.f));
		Side = (Side + Move * 0.8).GetSafeNormal();
		if (Mode->Nav()->Nearest(Me->GetFeet() + Side * 80.0, 50.f) >= 0) return Side;
		Strafe = -Strafe;
	}
	return Move;
}

FName FFBotBrain::BestWeapon(const AFFCharacter* Me, float Dist)
{
	FName Best = FFOD::WeaponOrder()[0];
	float Top = 1.f;
	for (int32 S = 1; S < FFOD::WeaponCount; S++)
	{
		if (Me->Arena->Ammo[S] <= 0) continue;
		const FName W = FFOD::WeaponOrder()[S];
		float V = 3.f;
		if (W == "rocket") V = Dist > 350.f && Dist < 1800.f ? 8.f : 0.5f;
		else if (W == "shotgun") V = Dist < 800.f ? 9.f : 1.5f;
		else if (W == "sniper") V = Dist > 1400.f ? 9.f : 3.f;
		else if (W == "rifle") V = 6.f;
		else if (W == "smg") V = Dist < 1500.f ? 5.f : 3.f;
		if (W == Me->WeaponId) V += 1.f;
		if (V > Top) { Top = V; Best = W; }
	}
	return Best;
}

FVector FFBotBrain::Goal(AFFOverdriveMode* Mode, const AFFCharacter* Me, const AFFCharacter* Foe, double Now) const
{
	const FVector Pos = Me->GetFeet();
	const UFFArena* A = Me->Arena;
	const AFFArenaItem* Best = nullptr;
	double Top = 0.06;
	for (const AFFArenaItem* It : Mode->GetItems())
	{
		if (!IsValid(It) || (!It->bActive && !(It->bRandom && It->RespawnAt - Now < 5.0))) continue;
		const FFODItem* Def = FFOD::FindItem(It->Kind);
		if (!Def) continue;
		float Want = 0.f;
		if (It->bRandom || Def->Power >= 0) Want = 6.f;
		else if (Def->bWeapon)
		{
			const int32 Have = A->Ammo[FFOD::WeaponSlot(It->Kind)];
			Want = Have < 0 ? 5.f : (Have < FFWeapons::Get(It->Kind).Mag / 2 ? 2.f : 0.f);
		}
		else if (It->Kind == "mega") Want = Me->Health < 180 ? 5.f : 0.f;
		else if (It->Kind == "health" || It->Kind == "health_big") Want = FMath::Max(0.f, (100.f - Me->Health) / 14.f);
		else if (It->Kind == "armor" || It->Kind == "armor_heavy") Want = A->Armor < 100 ? 3.5f : 0.f;
		else if (It->Kind == "shard") Want = 0.6f;
		else if (It->Kind == "ammo") Want = 0.8f;
		const double V = Want * FMath::FRandRange(0.6, 1.4) / (4.0 + FVector::Dist(Pos, It->GetActorLocation()) / 100.0);
		if (V > Top) { Top = V; Best = It; }
	}
	if (Best) return Best->GetActorLocation();
	if (Foe && Me->Health > 40) return Foe->GetFeet();
	const TArray<FVector>& N = Mode->Nav()->Nodes;
	return N[FMath::RandHelper(N.Num())];
}

#include "FFGoal.h"
#include "FFCharacter.h"
#include "FFGoalState.h"
#include "FFOverdrive.h"
#include "FFOverdriveFx.h"
#include "FFPlayerState.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/World.h"
#include "GameFramework/PlayerController.h"
#include "Net/UnrealNetwork.h"

// Gewrichten van een vermiste, en de hoeken die daarbij horen (positief = naar voren)
enum { GoalHips, GoalThighL, GoalShinL, GoalThighR, GoalShinR, GoalChest, GoalArmL, GoalForeL, GoalArmR, GoalForeR, GoalJointCount };
static constexpr int32 GoalFlagParts = 5;

AFFGoal::AFFGoal()
{
	PrimaryActorTick.bCanEverTick = true;
	bReplicates = true;
	bAlwaysRelevant = true;
	SetNetUpdateFrequency(15.f);
	RootComponent = CreateDefaultSubobject<USceneComponent>(TEXT("Root"));
}

void AFFGoal::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME(AFFGoal, Kind);
	DOREPLIFETIME(AFFGoal, State);
	DOREPLIFETIME(AFFGoal, Team);
	DOREPLIFETIME(AFFGoal, Sub);
	DOREPLIFETIME(AFFGoal, Look);
	DOREPLIFETIME(AFFGoal, Radius);
	DOREPLIFETIME(AFFGoal, Progress);
	DOREPLIFETIME(AFFGoal, Pos);
	DOREPLIFETIME(AFFGoal, Yaw);
	DOREPLIFETIME(AFFGoal, Who);
}

// ------------------------------------------------------------------ modellen

UStaticMeshComponent* AFFGoal::Add(AFFOverdriveFx* Fx, USceneComponent* Parent, uint8 Shape, const FVector& Loc, const FVector& Size, UMaterialInterface* M, const FRotator& Rot)
{
	FFODPart P;
	P.Shape = Shape;
	P.Loc = Loc;
	P.Size = Size;
	P.Rot = Rot;
	return Fx->MakePart(this, Parent, P, M);
}

USceneComponent* AFFGoal::Joint(USceneComponent* Parent, const FVector& Loc)
{
	USceneComponent* J = NewObject<USceneComponent>(this);
	J->SetupAttachment(Parent);
	J->SetRelativeLocation(Loc);
	J->RegisterComponent();
	Joints.Add(J);
	return J;
}

void AFFGoal::Build(AFFOverdriveFx* Fx)
{
	bBuilt = true;
	SetActorLocationAndRotation(Pos, FRotator(0.f, Yaw, 0.f));
	NextCall = GetWorld()->GetTimeSeconds() + FMath::FRandRange(2.f, FFGoals::CallEvery);
	if (GetKind() == EFFGoalKind::Person) { BuildPerson(Fx); return; }
	if (GetKind() == EFFGoalKind::Flag) { BuildFlag(Fx); return; }

	// Ring op de vloer, uit korte balkjes
	UMaterialInterface* M = Fx->Glow(FLinearColor::White, 1.f);
	const int32 N = FMath::RoundToInt32(Radius / 10.f);
	const float Wide = 2.f * PI * Radius / N * 0.8f;
	for (int32 i = 0; i < N; i++)
	{
		const FRotator R(0.f, 360.f * i / N, 0.f);
		Painted.Add(Add(Fx, RootComponent, 0, R.Vector() * Radius + FVector(0, 0, 2), FVector(10, Wide, 2), M, R));
	}
	if (GetKind() != EFFGoalKind::Rescue) return;
	Painted.Add(Add(Fx, RootComponent, 0, FVector(0, 0, 2), FVector(110, 35, 2), M));
	Painted.Add(Add(Fx, RootComponent, 0, FVector(0, 0, 2.1f), FVector(35, 110, 2), M));
}

/** Gewone kleren, bij iedereen dezelfde persoon (hangt alleen van Look af). */
void AFFGoal::BuildPerson(AFFOverdriveFx* Fx)
{
	static const FLinearColor Shirts[] = { FLinearColor(0.35f, 0.35f, 0.36f), FLinearColor(0.03f, 0.05f, 0.14f), FLinearColor(0.5f, 0.45f, 0.36f), FLinearColor(0.22f, 0.04f, 0.04f), FLinearColor(0.05f, 0.16f, 0.17f) };
	static const FLinearColor Trousers[] = { FLinearColor(0.03f, 0.05f, 0.1f), FLinearColor(0.05f, 0.05f, 0.05f), FLinearColor(0.2f, 0.15f, 0.09f), FLinearColor(0.12f, 0.13f, 0.14f) };
	static const FLinearColor Hairs[] = { FLinearColor(0.02f, 0.015f, 0.01f), FLinearColor(0.09f, 0.04f, 0.015f), FLinearColor(0.35f, 0.22f, 0.08f), FLinearColor(0.4f, 0.4f, 0.4f) };
	const TArray<FLinearColor>& Skins = FFFCharacterLook::SkinColors();
	UMaterialInterface* Shirt = Fx->Solid(Shirts[Look % UE_ARRAY_COUNT(Shirts)]);
	UMaterialInterface* Trouser = Fx->Solid(Trousers[(Look / 5) % UE_ARRAY_COUNT(Trousers)]);
	UMaterialInterface* Hair = Fx->Solid(Hairs[(Look / 3) % UE_ARRAY_COUNT(Hairs)]);
	UMaterialInterface* Skin = Fx->Solid(Skins[(Look / 2) % Skins.Num()]);
	UMaterialInterface* Shoe = Fx->Solid(FLinearColor(0.03f, 0.025f, 0.02f));

	// Zelfde volgorde als de opsomming bovenaan
	USceneComponent* Hips = Joint(RootComponent, FVector(0, 0, 95));
	for (int32 Side = -1; Side <= 1; Side += 2)
	{
		USceneComponent* Thigh = Joint(Hips, FVector(0, 10.f * Side, 0));
		Add(Fx, Thigh, 1, FVector(0, 0, -22), FVector(17, 16, 47), Trouser);
		USceneComponent* Shin = Joint(Thigh, FVector(0, 0, -45));
		Add(Fx, Shin, 2, FVector::ZeroVector, FVector(15, 14, 15), Trouser);
		Add(Fx, Shin, 1, FVector(0, 0, -20), FVector(13, 12, 42), Trouser);
		Add(Fx, Shin, 2, FVector(5, 0, -44), FVector(28, 11, 11), Shoe);
	}
	USceneComponent* Chest = Joint(Hips, FVector::ZeroVector);
	Add(Fx, Chest, 2, FVector(0, 0, 3), FVector(24, 34, 24), Trouser);
	Add(Fx, Chest, 1, FVector(0, 0, 26), FVector(23, 35, 42), Shirt);
	Add(Fx, Chest, 2, FVector(0, 0, 46), FVector(24, 43, 20), Shirt);
	Add(Fx, Chest, 1, FVector(0, 0, 58), FVector(11, 11, 12), Skin);
	Add(Fx, Chest, 2, FVector(2, 0, 71), FVector(21, 18, 25), Skin);
	Add(Fx, Chest, 2, FVector(-1.5f, 0, 75), FVector(23, 20, 22), Hair);
	for (int32 Side = -1; Side <= 1; Side += 2)
	{
		USceneComponent* Shoulder = Joint(Chest, FVector(0, 22.f * Side, 49));
		Add(Fx, Shoulder, 2, FVector::ZeroVector, FVector(14, 13, 14), Shirt);
		Add(Fx, Shoulder, 1, FVector(0, 0, -14), FVector(11, 11, 29), Shirt);
		USceneComponent* Elbow = Joint(Shoulder, FVector(0, 0, -28));
		Add(Fx, Elbow, 2, FVector::ZeroVector, FVector(10, 10, 10), Shirt);
		Add(Fx, Elbow, 1, FVector(0, 0, -12), FVector(8.5f, 8.5f, 25), Skin);
		Add(Fx, Elbow, 2, FVector(0, 0, -28), FVector(9, 6, 12), Skin);
	}
	TickPerson(Fx, 100.f);        // meteen in de juiste houding
}

/** Stok met een doek uit smalle banen, die elk iets verder draaien: zo golft hij. */
void AFFGoal::BuildFlag(AFFOverdriveFx* Fx)
{
	UMaterialInterface* Metal = Fx->Solid(FLinearColor(0.3f, 0.3f, 0.28f));
	Add(Fx, RootComponent, 1, FVector(0, 0, 3), FVector(40, 40, 6), Metal);
	Add(Fx, RootComponent, 1, FVector(0, 0, 115), FVector(4, 4, 220), Metal);
	Add(Fx, RootComponent, 2, FVector(0, 0, 227), FVector(8, 8, 8), Metal);
	UMaterialInterface* M = Fx->Glow(FLinearColor::White, 1.f);
	USceneComponent* Parent = RootComponent;
	FVector At(-2, 0, 188);
	for (int32 k = 0; k < GoalFlagParts; k++)
	{
		Parent = Joint(Parent, At);
		Painted.Add(Add(Fx, Parent, 0, FVector(-10, 0, 0), FVector(21, 1.2f, 62), M));
		At = FVector(-20, 0, 0);
	}
}

void AFFGoal::Paint(AFFOverdriveFx* Fx)
{
	PaintedFor = Team;
	const FLinearColor C = Team == 1 ? FLinearColor(0.05f, 0.16f, 0.75f) : (Team == 2 ? FLinearColor(0.75f, 0.06f, 0.03f) : FLinearColor(0.55f, 0.55f, 0.5f));
	UMaterialInterface* M = Fx->Glow(C, 1.f);
	for (UStaticMeshComponent* P : Painted) if (P) P->SetMaterial(0, M);
}

// ------------------------------------------------------------------ elk frame

void AFFGoal::Tick(float Dt)
{
	Super::Tick(Dt);
	AFFOverdriveFx* Fx = AFFOverdriveFx::Get(GetWorld());
	if (!Fx || (GetKind() != EFFGoalKind::Person && Radius <= 0.f)) return;   // dedicated server tekent niets
	if (!bBuilt) Build(Fx);
	if (Painted.Num() > 0 && PaintedFor != Team) Paint(Fx);
	if (GetKind() == EFFGoalKind::Person) TickPerson(Fx, Dt);
	else if (GetKind() == EFFGoalKind::Flag) TickFlag(Dt);
}

void AFFGoal::TickPerson(AFFOverdriveFx* Fx, float Dt)
{
	const double Now = GetWorld()->GetTimeSeconds();
	const FVector Before = GetActorLocation(), Want = Pos;
	const FVector Here = FVector::Dist(Before, Want) > 300.0 ? Want : FMath::VInterpTo(Before, Want, Dt, 12.f);
	SetActorLocationAndRotation(Here, FMath::RInterpTo(GetActorRotation(), FRotator(0.f, Yaw, 0.f), Dt, 10.f));
	Speed = FMath::FInterpTo(Speed, FMath::Min(float(FVector::Dist2D(Here, Before)) / FMath::Max(Dt, 0.001f), 800.f), Dt, 10.f);
	const bool bUp = GetState() == EFFGoalState::Moving, bHelped = GetState() == EFFGoalState::Finding;
	const int32 Pose = bUp ? 3 : (GetState() == EFFGoalState::Dropped ? 2 : Sub);     // achtergelaten: op de hurken

	// Kantel van het hele lijf, dij en scheen links en rechts, borst, arm en onderarm links en rechts
	static const float Poses[4][GoalJointCount] = {
		{ 0, 128, -108, 118, -96, 6, 52, 34, 52, 34 },      // zit met opgetrokken knieen
		{ 90, 0, 0, 38, -66, 0, 14, 30, 46, 84 },           // ligt op de rug
		{ 0, 112, -138, 96, -122, -24, 74, 46, 74, 46 },    // hurkt
		{ 0, 0, 0, 0, 0, -3, 6, 16, 6, 16 },                // staat
	};
	static const float Heights[4] = { 14.f, 14.f, 38.f, 94.f };
	for (int32 k = 0; k < GoalJointCount; k++) Angles[k] = FMath::FInterpConstantTo(Angles[k], Poses[Pose][k], Dt, 260.f);
	const FVector Hip = Joints[GoalHips]->GetRelativeLocation();
	const float Height = FMath::FInterpConstantTo(float(Hip.Z), Heights[Pose], Dt, 170.f);

	WalkPhase = FMath::Fmod(WalkPhase + Dt * Speed / 55.f, 2.f * PI);
	const float Swing = bUp ? FMath::Sin(WalkPhase) * 32.f * FMath::Min(Speed / 420.f, 1.3f) : 0.f;
	const float BendL = FMath::Max(0.f, -FMath::Cos(WalkPhase)) * FMath::Abs(Swing) * 1.3f, BendR = FMath::Max(0.f, FMath::Cos(WalkPhase)) * FMath::Abs(Swing) * 1.3f;
	const float Extra[GoalJointCount] = { 0, Swing, -BendL, -Swing, -BendR, 0, -Swing, 0, Swing, 0 };
	const bool bWave = (bHelped || Now < WaveUntil) && Pose != 1;
	for (int32 k = 0; k < GoalJointCount; k++) Joints[k]->SetRelativeRotation(FRotator(Angles[k] + Extra[k], 0.f, 0.f));
	Joints[GoalHips]->SetRelativeLocation(FVector(0, 0, Height));
	if (bWave)
	{
		Joints[GoalArmR]->SetRelativeRotation(FRotator(165.f, 0.f, 0.f));
		Joints[GoalForeR]->SetRelativeRotation(FRotator(0.f, 0.f, 24.f * FMath::Sin(Now * 9.0)));
	}

	if (bUp || bHelped || Now < NextCall) return;
	NextCall = Now + FFGoals::CallEvery * FMath::FRandRange(0.75f, 1.25f);
	WaveUntil = Now + 2.5;
	const APlayerController* PC = GetWorld()->GetFirstPlayerController();
	if (!PC) return;
	FVector Ear;
	FRotator View;
	PC->GetPlayerViewPoint(Ear, View);
	static const FName Voices[] = { "help_a", "help_b", "help_c" };
	if (FVector::Dist(Ear, Want) < FFGoals::CallRange) Fx->Sound(Voices[Look % 3], Want + FVector(0, 0, 80));
}

void AFFGoal::TickFlag(float Dt)
{
	const float Now = float(FMath::Fmod(GetWorld()->GetTimeSeconds(), 1000.0));
	const AFFCharacter* Carrier = GetState() == EFFGoalState::Moving && Who ? Cast<AFFCharacter>(Who->GetPawn()) : nullptr;
	if (Carrier)
	{
		// Op de rug van de drager, op zijn vloeiende plek. Zelf zie je hem niet, dan zit hij in de weg.
		const FRotator Body(0.f, Carrier->GetActorRotation().Yaw, 0.f);
		SetActorLocationAndRotation(Carrier->GetFeet() + Body.RotateVector(FVector(-24, 0, 45)), FRotator(14.f, Body.Yaw, 0.f));
	}
	else
	{
		const FVector Before = GetActorLocation(), Want = Pos;
		SetActorLocation(FVector::Dist(Before, Want) > 300.0 ? Want : FMath::VInterpTo(Before, Want, Dt, 12.f));
		SetActorRotation(FRotator(GetState() == EFFGoalState::Dropped ? 38.f : 0.f, Yaw, 0.f));
	}
	RootComponent->SetVisibility(!(Carrier && Carrier->IsLocalHuman() && Carrier->IsFirstPerson()), true);
	const float Pace = Carrier ? 9.f : 5.f;
	for (int32 k = 0; k < Joints.Num(); k++) Joints[k]->SetRelativeRotation(FRotator(0.f, FMath::Sin(Now * Pace - k * 0.9f + Team) * (k == 0 ? 6.f : 13.f), 0.f));
}

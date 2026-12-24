#include "FFArenaRocket.h"
#include "FFOverdriveFx.h"
#include "FFOverdriveMode.h"
#include "FFOverdrive.h"
#include "Components/SceneComponent.h"
#include "Engine/World.h"
#include "Net/UnrealNetwork.h"

AFFArenaRocket::AFFArenaRocket()
{
	PrimaryActorTick.bCanEverTick = true;
	bReplicates = true;
	bAlwaysRelevant = true;
	SetNetUpdateFrequency(20.f);
	InitialLifeSpan = 8.f;
	RootComponent = CreateDefaultSubobject<USceneComponent>(TEXT("Root"));
}

void AFFArenaRocket::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME_CONDITION(AFFArenaRocket, Vel, COND_InitialOnly);
}

void AFFArenaRocket::Tick(float Dt)
{
	Super::Tick(Dt);
	if (AFFOverdriveFx* Fx = AFFOverdriveFx::Get(GetWorld()))
	{
		if (!bBuilt && !FVector(Vel).IsNearlyZero())
		{
			bBuilt = true;
			SetActorRotation(FVector(Vel).Rotation());
			// Iets rechtsonder, zodat hij uit de buis lijkt te komen
			const auto Add = [&](uint8 Shape, FVector Loc, FVector Size, UMaterialInterface* M)
			{
				FFODPart P;
				P.Shape = Shape; P.Loc = Loc + FVector(60, 10, -10); P.Size = Size; P.Rot = FRotator(Shape == 3 ? -90.f : 90.f, 0, 0);
				Fx->MakePart(this, RootComponent, P, M);
			};
			Add(1, FVector::ZeroVector, FVector(10, 10, 30), Fx->PartMaterial("solid", FLinearColor(0.09f, 0.1f, 0.07f)));
			Add(3, FVector(20, 0, 0), FVector(10, 10, 12), Fx->PartMaterial("solid", FLinearColor(0.6f, 0.04f, 0.02f)));
			Add(2, FVector(-18, 0, 0), FVector(16), Fx->Glow(FLinearColor(1.f, 0.4f, 0.06f), 1.f));
		}
		Trail -= Dt;
		if (Trail <= 0.f)
		{
			Trail = 0.03f;
			Fx->Puff(GetActorLocation() + GetActorQuat().RotateVector(FVector(30, 10, -10)), 10.f, 0.35f, FLinearColor(0.5f, 0.48f, 0.44f, 0.4f), 2.2f);
		}
	}
	if (!HasAuthority()) AddActorWorldOffset(FVector(Vel) * Dt);
	else if (AFFOverdriveMode* GM = GetWorld()->GetAuthGameMode<AFFOverdriveMode>()) GM->StepRocket(this, Dt);
}

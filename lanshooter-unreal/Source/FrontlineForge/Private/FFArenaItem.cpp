#include "FFArenaItem.h"
#include "FFOverdrive.h"
#include "FFOverdriveFx.h"
#include "Components/StaticMeshComponent.h"
#include "Net/UnrealNetwork.h"

AFFArenaItem::AFFArenaItem()
{
	PrimaryActorTick.bCanEverTick = true;
	bReplicates = true;
	bAlwaysRelevant = true;
	SetNetUpdateFrequency(5.f);
	RootComponent = CreateDefaultSubobject<USceneComponent>(TEXT("Root"));
	Spin = CreateDefaultSubobject<USceneComponent>(TEXT("Spin"));
	Spin->SetupAttachment(RootComponent);
	Phase = FMath::FRandRange(0.f, 6.f);
}

void AFFArenaItem::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME(AFFArenaItem, Kind);
	DOREPLIFETIME(AFFArenaItem, bActive);
	DOREPLIFETIME(AFFArenaItem, bRandom);
}

void AFFArenaItem::ServerSet(FName InKind, bool bInActive)
{
	Kind = InKind;
	bActive = bInActive;
	ForceNetUpdate();
}

void AFFArenaItem::Rebuild(AFFOverdriveFx* Fx)
{
	for (UStaticMeshComponent* C : Parts) if (C) C->DestroyComponent();
	Parts.Reset();
	BuiltKind = Kind;
	bShown = false;
	const FFODItem* Def = FFOD::FindItem(Kind);
	if (!Def) return;
	const FLinearColor Ring = bRandom ? FLinearColor(0.45f, 0.21f, 1.f) : Def->Color;
	const auto Add = [this, Fx](USceneComponent* Parent, const FFODPart& P, UMaterialInterface* M)
	{
		UStaticMeshComponent* C = Fx->MakePart(this, Parent, P, M);
		C->SetCullDistance(5000.f);
		Parts.Add(C);
	};
	FFODPart Disc;
	Disc.Shape = 1; Disc.Loc = FVector(0, 0, 1.5f); Disc.Size = FVector(84, 84, 3);
	Add(RootComponent, Disc, Fx->Glow(Ring, 0.45f));   // blijft liggen, zo zie je waar iets terugkomt
	for (const FFODPart& P : FFOD::ItemParts(Kind)) Add(Spin, P, Fx->PartMaterial(P.Color, Def->Color));
	Spin->SetRelativeScale3D(FVector(Def->bWeapon ? 1.25f : 1.f));
	for (int32 i = 1; i < Parts.Num(); i++) Parts[i]->SetVisibility(false);
}

void AFFArenaItem::Tick(float Dt)
{
	Super::Tick(Dt);
	AFFOverdriveFx* Fx = AFFOverdriveFx::Get(GetWorld());
	if (!Fx || Kind.IsNone()) return;              // dedicated server tekent niets
	if (BuiltKind != Kind) Rebuild(Fx);
	if (bShown != bActive)
	{
		bShown = bActive;
		for (int32 i = 1; i < Parts.Num(); i++) Parts[i]->SetVisibility(bShown);
		const FFODItem* Def = FFOD::FindItem(Kind);
		if (bShown && Def) Fx->Puff(GetActorLocation() + FVector(0, 0, 60), 25.f, 0.3f, Def->Color.CopyWithNewOpacity(0.5f), 2.f);
	}
	if (!bShown) return;
	Phase += Dt;
	Spin->SetRelativeLocationAndRotation(FVector(0, 0, 62.f + FMath::Sin(Phase * 2.2f) * 7.f), FRotator(0.f, FMath::Fmod(Phase * 92.f, 360.f), 0.f));
}

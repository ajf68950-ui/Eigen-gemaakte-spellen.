#include "FFCharacter.h"
#include "FFGameMode.h"
#include "FFPlayerState.h"
#include "FFPlayerController.h"
#include "FFWeapons.h"
#include "FFMovement.h"
#include "FFArena.h"
#include "FFOverdriveFx.h"
#include "Camera/CameraComponent.h"
#include "GameFramework/SpringArmComponent.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "Components/CapsuleComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Components/PointLightComponent.h"
#include "Materials/MaterialInstanceDynamic.h"
#include "Engine/StaticMesh.h"
#include "UObject/ConstructorHelpers.h"
#include "Net/UnrealNetwork.h"
#include "Engine/World.h"
#include "EngineUtils.h"
#include "HAL/IConsoleManager.h"
#include "InputCoreTypes.h"
#include "Camera/PlayerCameraManager.h"
#include "GameFramework/PlayerController.h"
#include "TimerManager.h"

static constexpr float CapsuleHalf = 92.f;
static constexpr float WalkSpeed = 420.f;
static constexpr float SprintSpeed = 640.f;
static constexpr float AimSpeed = 250.f;

AFFCharacter::AFFCharacter(const FObjectInitializer& ObjectInitializer)
	: Super(ObjectInitializer.SetDefaultSubobjectClass<UFFMovement>(ACharacter::CharacterMovementComponentName))
{
	PrimaryActorTick.bCanEverTick = true;
	bReplicates = true;
	SetNetUpdateFrequency(30.f);

	GetCapsuleComponent()->InitCapsuleSize(34.f, CapsuleHalf);
	bUseControllerRotationYaw = true;
	bUseControllerRotationPitch = false;

	UCharacterMovementComponent* M = GetCharacterMovement();
	M->MaxWalkSpeed = WalkSpeed;
	M->MaxWalkSpeedCrouched = 200.f;
	M->JumpZVelocity = 420.f;
	M->AirControl = 0.15f;
	M->NavAgentProps.bCanCrouch = true;
	M->SetCrouchedHalfHeight(60.f);
	M->bOrientRotationToMovement = false;
	BaseEyeHeight = 64.f;
	CrouchedEyeHeight = 40.f;

	// Het standaard skeletmesh van ACharacter gebruiken we (nog) niet.
	GetMesh()->SetVisibility(false);
	GetMesh()->SetCollisionEnabled(ECollisionEnabled::NoCollision);

	Arena = CreateDefaultSubobject<UFFArena>(TEXT("Arena"));

	FPCamera = CreateDefaultSubobject<UCameraComponent>(TEXT("FPCamera"));
	FPCamera->SetupAttachment(GetCapsuleComponent());
	FPCamera->SetRelativeLocation(FVector(4.f, 0.f, 64.f));
	FPCamera->bUsePawnControlRotation = true;
	FPCamera->SetFieldOfView(90.f);

	Arm = CreateDefaultSubobject<USpringArmComponent>(TEXT("Arm"));
	Arm->SetupAttachment(GetCapsuleComponent());
	Arm->SetRelativeLocation(FVector(0.f, 0.f, 62.f));
	Arm->TargetArmLength = 175.f;
	Arm->SocketOffset = FVector(0.f, 75.f, 8.f);  // over de rechterschouder (zoals Godot 0.75, 0.08, 1.75)
	Arm->bUsePawnControlRotation = true;
	Arm->ProbeSize = 10.f;
	Arm->bInheritRoll = false;

	TPCamera = CreateDefaultSubobject<UCameraComponent>(TEXT("TPCamera"));
	TPCamera->SetupAttachment(Arm);
	TPCamera->SetFieldOfView(85.f);
	TPCamera->SetAutoActivate(false);

	BodyRoot = CreateDefaultSubobject<USceneComponent>(TEXT("BodyRoot"));
	BodyRoot->SetupAttachment(GetCapsuleComponent());
	BodyRoot->SetRelativeLocation(FVector(0.f, 0.f, -CapsuleHalf));

	FPWeaponRoot = CreateDefaultSubobject<USceneComponent>(TEXT("FPWeaponRoot"));
	FPWeaponRoot->SetupAttachment(FPCamera);
	FPWeaponRoot->SetRelativeLocation(FVector(30.f, 13.f, -15.f));

	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cube(TEXT("/Engine/BasicShapes/Cube.Cube"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cyl(TEXT("/Engine/BasicShapes/Cylinder.Cylinder"));
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Sph(TEXT("/Engine/BasicShapes/Sphere.Sphere"));
	static ConstructorHelpers::FObjectFinder<UMaterialInterface> Mat(TEXT("/Engine/BasicShapes/BasicShapeMaterial.BasicShapeMaterial"));
	CubeMesh = Cube.Object;
	CylMesh = Cyl.Object;
	SphereMesh = Sph.Object;
	BaseMat = Mat.Object;
}

void AFFCharacter::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME(AFFCharacter, bDead);
	DOREPLIFETIME(AFFCharacter, Health);
	DOREPLIFETIME(AFFCharacter, WeaponId);
	DOREPLIFETIME_CONDITION(AFFCharacter, AmmoMag, COND_OwnerOnly);
	DOREPLIFETIME_CONDITION(AFFCharacter, AmmoReserve, COND_OwnerOnly);
	DOREPLIFETIME(AFFCharacter, bReloading);
	DOREPLIFETIME(AFFCharacter, bSprinting);
	DOREPLIFETIME_CONDITION(AFFCharacter, bProne, COND_SimulatedOnly);
	DOREPLIFETIME_CONDITION(AFFCharacter, LeanWish, COND_SkipOwner);
}

void AFFCharacter::BeginPlay()
{
	Super::BeginPlay();
	AddTickPrerequisiteComponent(GetCharacterMovement());   // camera na de beweging bijwerken
	if (GetNetMode() != NM_DedicatedServer)
	{
		BuildBody();
		BuildWeaponModels();
		ApplyLook();
		UpdateViewMode();
	}
	if (AFFPlayerController* PC = Cast<AFFPlayerController>(GetController()))
	{
		PC->ApplySettingsToPawn(this);
	}
}

void AFFCharacter::PossessedBy(AController* NewController)
{
	Super::PossessedBy(NewController);
	if (AFFPlayerController* PC = Cast<AFFPlayerController>(NewController)) PC->ApplySettingsToPawn(this);
	UpdateViewMode();
	ApplyLook();
}

void AFFCharacter::OnRep_Controller()
{
	Super::OnRep_Controller();
	if (AFFPlayerController* PC = Cast<AFFPlayerController>(GetController())) PC->ApplySettingsToPawn(this);
	UpdateViewMode();
}

void AFFCharacter::OnRep_PlayerState()
{
	Super::OnRep_PlayerState();
	UpdateViewMode();
	ApplyLook();
	if (AFFPlayerController* PC = Cast<AFFPlayerController>(GetController()))
	{
		PC->ApplySettingsToPawn(this);
	}
}

void AFFCharacter::ServerInitWeapon(FName InWeapon)
{
	WeaponId = FFWeapons::IsValid(InWeapon) ? InWeapon : FFWeapons::Default();
	const FFWeaponDef& D = FFWeapons::Get(WeaponId);
	AmmoMag = D.Mag;
	AmmoReserve = D.Reserve;
	Health = FFWeapons::MaxHealth;
	bDead = false;
}

// ------------------------------------------------------------------ uiterlijk

UMaterialInterface* AFFCharacter::Color(FName Key, const FLinearColor& C)
{
	if (TObjectPtr<UMaterialInterface>* F = ColorCache.Find(Key))
	{
		if (UMaterialInstanceDynamic* MID = Cast<UMaterialInstanceDynamic>(*F)) MID->SetVectorParameterValue(TEXT("Color"), C);
		return *F;
	}
	UMaterialInstanceDynamic* MID = UMaterialInstanceDynamic::Create(BaseMat, this);
	MID->SetVectorParameterValue(TEXT("Color"), C);
	ColorCache.Add(Key, MID);
	return MID;
}

UStaticMeshComponent* AFFCharacter::Part(USceneComponent* Parent, UStaticMesh* InMesh, const FVector& Loc, const FVector& Size, const FRotator& Rot, FName ColorKey, bool bFirstPersonOnly)
{
	UStaticMeshComponent* C = NewObject<UStaticMeshComponent>(this);
	C->SetStaticMesh(InMesh);
	C->SetupAttachment(Parent);
	C->SetRelativeLocationAndRotation(Loc, Rot);
	C->SetRelativeScale3D(Size / 100.f);           // basisvormen zijn 100 cm
	C->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	C->SetGenerateOverlapEvents(false);
	C->SetMaterial(0, Color(ColorKey, FLinearColor::Gray));
	C->ComponentTags.Add(ColorKey);
	if (bFirstPersonOnly)
	{
		C->SetOnlyOwnerSee(true);
		C->SetCastShadow(false);
		WeaponParts.Add(C);
	}
	else
	{
		BodyParts.Add(C);
	}
	C->RegisterComponent();
	return C;
}

static USceneComponent* Pivot(AActor* Owner, USceneComponent* Parent, const FVector& Loc)
{
	USceneComponent* S = NewObject<USceneComponent>(Owner);
	S->SetupAttachment(Parent);
	S->SetRelativeLocation(Loc);
	S->RegisterComponent();
	return S;
}

void AFFCharacter::BuildBody()
{
	// Maten in cm vanaf de voeten (soldaat ~1,85 m). Kleur-sleutels worden in
	// ApplyLook ingevuld vanuit de karaktermaker.
	const FRotator R0 = FRotator::ZeroRotator;
	for (int32 Side = -1; Side <= 1; Side += 2)
	{
		USceneComponent* Hip = Pivot(this, BodyRoot, FVector(0.f, 11.f * Side, 95.f));
		Part(Hip, CylMesh, FVector(0, 0, -22), FVector(17, 17, 46), R0, "pants", false);
		USceneComponent* Knee = Pivot(this, Hip, FVector(0.f, 0.f, -45.f));
		Part(Knee, CylMesh, FVector(0, 0, -21), FVector(13.5f, 13.5f, 42), R0, "pants", false);
		Part(Knee, SphereMesh, FVector(4, 0, 0), FVector(13, 12, 12), R0, "knee", false);
		Part(Knee, CubeMesh, FVector(4, 0, -44), FVector(29, 13, 11), R0, "boots", false);
		(Side < 0 ? LegL : LegR) = Hip;
		(Side < 0 ? KneeL : KneeR) = Knee;
	}
	Upper = Pivot(this, BodyRoot, FVector(0.f, 0.f, 95.f));
	Torso = Pivot(this, Upper, FVector::ZeroVector);
	Part(Torso, CubeMesh, FVector(0, 0, 4), FVector(22, 36, 12), R0, "pants", false);        // heup
	Part(Torso, CubeMesh, FVector(0, 0, 30), FVector(24, 40, 46), R0, "jacket", false);      // romp
	Part(Torso, CubeMesh, FVector(0, 0, 9), FVector(25, 39, 5), R0, "belt", false);          // riem
	Part(Torso, CubeMesh, FVector(0, 0, 33), FVector(31, 43, 34), R0, "vest", false);        // vest
	Part(Torso, CubeMesh, FVector(16, -9, 26), FVector(5, 10, 13), R0, "vest", false);       // magazijntassen
	Part(Torso, CubeMesh, FVector(16, 3, 26), FVector(5, 10, 13), R0, "vest", false);
	Part(Torso, CubeMesh, FVector(-17, 0, 35), FVector(8, 28, 28), R0, "vest", false);       // rugzakje

	Head = Pivot(this, Upper, FVector(0.f, 0.f, 57.f));
	Part(Head, CylMesh, FVector(0, 0, 0), FVector(11, 11, 12), R0, "skin", false);           // nek
	Part(Head, SphereMesh, FVector(1, 0, 13), FVector(21, 19, 25), R0, "skin", false);       // hoofd
	Part(Head, CubeMesh, FVector(10, 0, 14), FVector(2, 12, 2.5f), R0, "brow", false);        // wenkbrauwlijn
	Part(Head, SphereMesh, FVector(0, 0, 20), FVector(27, 25, 21), R0, "helmet", false);     // helm
	Part(Head, SphereMesh, FVector(0, 0, 21), FVector(28.5f, 26.5f, 20), R0, "net", false);  // net over de helm
	Part(Head, CylMesh, FVector(1, 0, 22), FVector(22, 21, 5), R0, "cap", false);            // pet
	Part(Head, CubeMesh, FVector(13, 0, 20), FVector(11, 15, 1.5f), R0, "cap", false);       // klep

	for (int32 Side = -1; Side <= 1; Side += 2)
	{
		USceneComponent* Shoulder = Pivot(this, Upper, FVector(0.f, 25.f * Side, 50.f));
		Part(Shoulder, SphereMesh, FVector(0, 0, -2), FVector(14, 14, 14), R0, "jacket", false);
		Part(Shoulder, CylMesh, FVector(0, 0, -15), FVector(11.5f, 11.5f, 30), R0, "jacket", false);
		USceneComponent* Elbow = Pivot(this, Shoulder, FVector(0.f, 0.f, -29.f));
		Part(Elbow, SphereMesh, FVector::ZeroVector, FVector(11, 11, 11), R0, "jacket", false);
		Part(Elbow, CylMesh, FVector(0, 0, -13), FVector(10, 10, 27), R0, "jacket", false);
		Part(Elbow, SphereMesh, FVector(0, 0, -29), FVector(9, 8, 11), R0, "hands", false);
		(Side < 0 ? ArmL : ArmR) = Shoulder;
		(Side < 0 ? ElbowL : ElbowR) = Elbow;
	}

	// Wapen in de handen (3e persoon, voor anderen)
	TPWeaponRoot = Pivot(this, Upper, FVector(20.f, 12.f, 37.f));

	// Mondingsvuur + licht (kort zichtbaar na een schot)
	MuzzleLight = NewObject<UPointLightComponent>(this);
	MuzzleLight->SetupAttachment(TPWeaponRoot);
	MuzzleLight->SetRelativeLocation(FVector(60.f, 0.f, 8.f));
	MuzzleLight->SetIntensity(0.f);
	MuzzleLight->SetLightColor(FLinearColor(1.f, 0.7f, 0.35f));
	MuzzleLight->SetAttenuationRadius(500.f);
	MuzzleLight->SetCastShadows(false);
	MuzzleLight->RegisterComponent();

	Tracer = NewObject<UStaticMeshComponent>(this);
	Tracer->SetStaticMesh(CubeMesh);
	Tracer->SetCollisionEnabled(ECollisionEnabled::NoCollision);
	Tracer->SetCastShadow(false);
	Tracer->SetMaterial(0, Color("tracer", FLinearColor(4.f, 3.f, 1.4f)));
	Tracer->SetUsingAbsoluteLocation(true);
	Tracer->SetUsingAbsoluteRotation(true);
	Tracer->SetUsingAbsoluteScale(true);
	Tracer->SetupAttachment(GetRootComponent());
	Tracer->SetVisibility(false);
	Tracer->RegisterComponent();
}

void AFFCharacter::BuildWeaponModels()
{
	if (BuiltWeapon == WeaponId || !TPWeaponRoot) return;
	BuiltWeapon = WeaponId;
	for (UStaticMeshComponent* C : WeaponParts) if (C) C->DestroyComponent();
	WeaponParts.Reset();
	TArray<TObjectPtr<UStaticMeshComponent>> Keep;
	for (UStaticMeshComponent* C : BodyParts)
	{
		if (C && C->GetAttachParent() == TPWeaponRoot) C->DestroyComponent();
		else Keep.Add(C);
	}
	BodyParts = Keep;

	// Een model, twee keer gebouwd: voor jezelf (1e persoon) en voor anderen.
	const FRotator Along(90.f, 0.f, 0.f);  // cilinder langs X (vooruit)
	auto Build = [&](USceneComponent* Root, bool bFP, UStaticMeshComponent*& OutFlash)
	{
		const FName Id = WeaponId;
		float MuzzleX = 60.f;
		if (Id == "shotgun" || Id == "rocket")      // alleen in Overdrive
		{
			UStaticMesh* const Shapes[] = { CubeMesh, CylMesh, SphereMesh, CylMesh };
			for (const FFODPart& P : FFOD::GunParts(Id, MuzzleX)) Part(Root, Shapes[P.Shape & 3], P.Loc, P.Size, P.Rot, P.Color, bFP);
		}
		else if (Id == "pistol")
		{
			Part(Root, CubeMesh, FVector(6, 0, 2), FVector(19, 3.2f, 3.6f), FRotator::ZeroRotator, "gun_metal", bFP);
			Part(Root, CubeMesh, FVector(-1, 0, -5), FVector(4.5f, 3, 10), FRotator(-15, 0, 0), "gun_poly", bFP);
			MuzzleX = 16.f;
		}
		else
		{
			const bool bSniper = Id == "sniper", bSmg = Id == "smg";
			const float Recv = bSniper ? 46.f : (bSmg ? 26.f : 38.f);
			const float Barrel = bSniper ? 52.f : (bSmg ? 10.f : 28.f);
			Part(Root, CubeMesh, FVector(Recv * 0.5f - 8.f, 0, 0), FVector(Recv, 5, 8), FRotator::ZeroRotator, "gun_metal", bFP);
			Part(Root, CylMesh, FVector(Recv - 8.f + Barrel * 0.5f, 0, 1.5f), FVector(2.6f, 2.6f, Barrel), Along, "gun_metal", bFP);
			Part(Root, CubeMesh, FVector(Recv - 8.f - 2.f, 0, 0), FVector(14, 5.5f, 6), FRotator::ZeroRotator, "gun_poly", bFP); // handguard
			Part(Root, CubeMesh, FVector(-17, 0, -3), FVector(bSmg ? 12.f : 20.f, 4.2f, 9), FRotator(-6, 0, 0), bSniper ? "gun_wood" : "gun_poly", bFP); // kolf
			Part(Root, CubeMesh, FVector(2, 0, -8), FVector(4, 3, 10), FRotator(-15, 0, 0), "gun_poly", bFP);   // pistoolgreep
			Part(Root, CubeMesh, FVector(10, 0, bSmg ? -12.f : -9.f), FVector(5, 3, bSmg ? 18.f : 12.f), FRotator(bSmg ? 0.f : 12.f, 0, 0), "gun_metal", bFP); // magazijn
			if (bSniper)
			{
				Part(Root, CylMesh, FVector(10, 0, 8), FVector(5, 5, 26), Along, "gun_metal", bFP);   // kijker
				Part(Root, CylMesh, FVector(24, 0, 8), FVector(6.5f, 6.5f, 4), Along, "gun_metal", bFP);
			}
			else
			{
				Part(Root, CubeMesh, FVector(6, 0, 6), FVector(7, 3, 4), FRotator::ZeroRotator, "gun_metal", bFP); // vizier
			}
			MuzzleX = Recv - 8.f + Barrel;
		}
		OutFlash = Part(Root, SphereMesh, FVector(MuzzleX + 4.f, 0, 1.5f), FVector(9, 6, 6), FRotator::ZeroRotator, "flash", bFP);
		OutFlash->SetCastShadow(false);
		OutFlash->SetVisibility(false);
	};
	UStaticMeshComponent* F1 = nullptr;
	UStaticMeshComponent* F2 = nullptr;
	Build(FPWeaponRoot, true, F1);
	Build(TPWeaponRoot, false, F2);
	MuzzleFlashFP = F1;
	MuzzleFlashTP = F2;
	Color("gun_metal", FLinearColor(0.025f, 0.025f, 0.028f));
	Color("gun_poly", FLinearColor(0.04f, 0.04f, 0.035f));
	Color("gun_wood", FLinearColor(0.12f, 0.06f, 0.025f));
	Color("gun_red", FLinearColor(0.6f, 0.04f, 0.02f));
	Color("flash", FLinearColor(8.f, 5.f, 1.5f));
	UpdateViewMode();
	if (WornPowers) DressPowers(WornPowers);
}

void AFFCharacter::ApplyLook()
{
	if (GetNetMode() == NM_DedicatedServer || BodyParts.Num() == 0) return;
	FFFCharacterLook L;
	if (AFFPlayerState* PS = GetPlayerState<AFFPlayerState>()) L = PS->Look;
	L.Sanitize();
	const TArray<FLinearColor>& Camo = FFFCharacterLook::CamoSets()[L.Camo];
	const FLinearColor Skin = FFFCharacterLook::SkinColors()[L.Skin];
	Color("skin", Skin);
	Color("brow", Skin * 0.6f);
	Color("jacket", Camo[0]);
	Color("pants", Camo[1]);
	Color("vest", Camo[2]);
	Color("helmet", Camo[2]);
	Color("net", Camo[0] * 0.7f);
	Color("cap", Camo[0]);
	Color("belt", FLinearColor(0.03f, 0.03f, 0.025f));
	Color("boots", FLinearColor(0.02f, 0.018f, 0.015f));
	Color("hands", L.bGloves ? FLinearColor(0.03f, 0.03f, 0.03f) : Skin);
	Color("knee", L.bKneepads ? FLinearColor(0.03f, 0.03f, 0.03f) : Camo[1]);

	const float Width = L.Build == 0 ? 0.9f : (L.Build == 2 ? 1.12f : 1.f);
	BodyRoot->SetRelativeScale3D(FVector(Width, Width, 1.f));
	for (UStaticMeshComponent* C : BodyParts)
	{
		if (!C) continue;
		const FName Key = C->ComponentTags.Num() ? C->ComponentTags[0] : NAME_None;
		bool bShow = true;
		if (Key == "vest") bShow = L.bVest;
		else if (Key == "helmet") bShow = L.Headgear >= 2;
		else if (Key == "net") bShow = L.Headgear == 3;
		else if (Key == "cap") bShow = L.Headgear == 1;
		C->SetVisibility(bShow);
	}
}

void AFFCharacter::UpdateViewMode()
{
	const bool bLocal = IsLocalHuman();
	const bool bFP = bLocal && bFirstPerson;
	FPCamera->SetActive(bFP);
	TPCamera->SetActive(!bFP);
	for (UStaticMeshComponent* C : BodyParts) if (C) C->SetOwnerNoSee(bFP);
	for (UStaticMeshComponent* C : Auras) if (C) C->SetOwnerNoSee(bFP);
	for (UStaticMeshComponent* C : WeaponParts)
	{
		if (!C) continue;
		C->SetHiddenInGame(!bFP);
		if (C == MuzzleFlashFP) C->SetVisibility(false);
	}
}

// ------------------------------------------------------------------ Overdrive

bool AFFCharacter::IsLocalHuman() const { return IsLocallyControlled() && Cast<APlayerController>(Controller) != nullptr; }

void AFFCharacter::DressPowers(uint8 Flags)
{
	WornPowers = Flags;
	for (UStaticMeshComponent* C : Auras) if (C) C->DestroyComponent();
	Auras.Reset();
	AFFOverdriveFx* Fx = AFFOverdriveFx::Get(GetWorld());
	if (!Fx || BodyParts.Num() == 0) return;
	const bool bGhost = Arena->Has(FFOD::Ghost);
	const FLinearColor Haze(0.32f, 0.89f, 1.f);
	for (const TArray<TObjectPtr<UStaticMeshComponent>>* List : { &BodyParts, &WeaponParts })
	{
		for (UStaticMeshComponent* C : *List)
		{
			if (!C || C->ComponentTags.Num() == 0 || C == MuzzleFlashFP || C == MuzzleFlashTP) continue;
			const TObjectPtr<UMaterialInterface>* Own = ColorCache.Find(C->ComponentTags[0]);
			C->SetMaterial(0, bGhost ? Fx->Glow(Haze, List == &BodyParts ? 0.05f : 0.15f) : (Own ? Own->Get() : nullptr));
			C->SetCastShadow(!bGhost && List == &BodyParts);
		}
	}
	// Per powerup een gekleurde gloed om het lijf; zelf zie je die alleen in 3e persoon
	float Size = 95.f;
	for (int32 k = 0; k < FFOD::PowerCount; k++)
	{
		if (k == FFOD::Ghost || !Arena->Has(k)) continue;
		FFODPart P;
		P.Shape = 2; P.Size = FVector(Size, Size, 205.f + Size - 95.f);
		UStaticMeshComponent* C = Fx->MakePart(this, GetCapsuleComponent(), P, Fx->Glow(FFOD::FindItem(FFOD::PowerId(k))->Color, bGhost ? 0.07f : 0.2f));
		C->SetOwnerNoSee(IsLocalHuman() && bFirstPerson);
		Auras.Add(C);
		Size += 10.f;
	}
}

// ------------------------------------------------------------------ input

void AFFCharacter::SetupPlayerInputComponent(UInputComponent* PIC)
{
	Super::SetupPlayerInputComponent(PIC);
	PIC->BindAxis("MoveForward", this, &AFFCharacter::MoveForward);
	PIC->BindAxis("MoveRight", this, &AFFCharacter::MoveRight);
	PIC->BindAxis("Turn", this, &AFFCharacter::Turn);
	PIC->BindAxis("LookUp", this, &AFFCharacter::LookUp);
	PIC->BindAxis("TurnRate", this, &AFFCharacter::TurnRate);
	PIC->BindAxis("LookUpRate", this, &AFFCharacter::LookUpRate);
	PIC->BindAction("Jump", IE_Pressed, this, &AFFCharacter::JumpPressed);
	PIC->BindAction("Jump", IE_Released, this, &AFFCharacter::JumpReleased);
	Arena->BindKeys(PIC);
	PIC->BindAction("Fire", IE_Pressed, this, &AFFCharacter::FirePressed);
	PIC->BindAction("Fire", IE_Released, this, &AFFCharacter::FireReleased);
	PIC->BindAction("Aim", IE_Pressed, this, &AFFCharacter::AimPressed);
	PIC->BindAction("Aim", IE_Released, this, &AFFCharacter::AimReleased);
	PIC->BindAction("Sprint", IE_Pressed, this, &AFFCharacter::SprintPressed);
	PIC->BindAction("Sprint", IE_Released, this, &AFFCharacter::SprintReleased);
	PIC->BindAction("Crouch", IE_Pressed, this, &AFFCharacter::CrouchPressed);
	PIC->BindAction("Crouch", IE_Released, this, &AFFCharacter::CrouchReleased);
	// Vaste toetsen: zo hoeft DefaultInput.ini (ook een door de editor herschreven versie) niet mee.
	PIC->BindKey(EKeys::Z, IE_Pressed, this, &AFFCharacter::PronePressed);
	PIC->BindAction("Reload", IE_Pressed, this, &AFFCharacter::ReloadPressed);
	PIC->BindAction("ToggleView", IE_Pressed, this, &AFFCharacter::ToggleView);
}

void AFFCharacter::MoveForward(float V) { if (!bInputBlocked && !bDead && V != 0.f) AddMovementInput(GetActorForwardVector(), V); }
void AFFCharacter::MoveRight(float V) { if (!bInputBlocked && !bDead && V != 0.f) AddMovementInput(GetActorRightVector(), V); }

void AFFCharacter::Turn(float V)
{
	if (bInputBlocked) return;
	const float Zoom = bAiming ? FFWeapons::Get(WeaponId).ZoomFov / BaseFov : 1.f;
	AddControllerYawInput(V * MouseSensitivity * Zoom);
}

void AFFCharacter::LookUp(float V)
{
	if (bInputBlocked) return;
	const float Zoom = bAiming ? FFWeapons::Get(WeaponId).ZoomFov / BaseFov : 1.f;
	AddControllerPitchInput(V * MouseSensitivity * Zoom * (bInvertY ? -1.f : 1.f));
}

void AFFCharacter::TurnRate(float V)
{
	if (bInputBlocked || V == 0.f) return;
	const float Zoom = bAiming ? 0.45f : 1.f;
	AddControllerYawInput(V * 60.f * PadSensitivity * Zoom * GetWorld()->GetDeltaSeconds());
}

void AFFCharacter::LookUpRate(float V)
{
	if (bInputBlocked || V == 0.f) return;
	const float Zoom = bAiming ? 0.45f : 1.f;
	AddControllerPitchInput(V * 45.f * PadSensitivity * Zoom * (bInvertY ? -1.f : 1.f) * GetWorld()->GetDeltaSeconds());
}

void AFFCharacter::JumpPressed()
{
	if (bInputBlocked || bDead) return;
	bJumpHeld = true;
	if (bCrouchKeyHeld || Arena->IsOn()) return;
	if (WantStance > 0) WantStance = 0;      // springen vanuit hurken of liggen = opstaan
	else Jump();
}

void AFFCharacter::FirePressed()
{
	if (bInputBlocked || bDead) return;
	bFireHeld = true;
	TryFireOnce();
}

void AFFCharacter::FireReleased() { bFireHeld = false; }
void AFFCharacter::AimPressed() { if (!bDead) bAiming = true; }
void AFFCharacter::AimReleased() { bAiming = false; }

void AFFCharacter::SprintPressed()
{
	if (bDead || Arena->IsOn()) return;      // in Overdrive ren je altijd
	if (WantStance == 1) WantStance = 0;     // sprinten = uit de hurk
	bSprinting = true;
	ServerSetSprint(true);
}

void AFFCharacter::SprintReleased()
{
	bSprinting = false;
	ServerSetSprint(false);
}

void AFFCharacter::ServerSetSprint_Implementation(bool bOn) { bSprinting = bOn; }

void AFFCharacter::CrouchPressed()
{
	if (bDead || bInputBlocked || Arena->IsOn()) return;
	const APlayerController* PC = Cast<APlayerController>(Controller);
	if (PC && PC->IsInputKeyDown(EKeys::Gamepad_FaceButton_Right))
	{
		PadCrouchTime = 0.f;                 // tik = hurken, vasthouden = liggen
		return;
	}
	bCrouchKeyHeld = true;                   // toetsenbord: hurken zolang je vasthoudt
	if (WantStance == 2) WantStance = 0;
}

void AFFCharacter::CrouchReleased()
{
	bCrouchKeyHeld = false;
	if (PadCrouchTime >= 0.f)
	{
		PadCrouchTime = -1.f;
		if (!bDead && !bInputBlocked) WantStance = WantStance == 1 ? 0 : 1;
	}
}

void AFFCharacter::PronePressed()
{
	if (bDead || bInputBlocked || Arena->IsOn()) return;
	if (WantStance == 2) { WantStance = 0; return; }
	if (!GetCharacterMovement()->IsMovingOnGround()) return;
	// Past je lichaam hier languit, eventueel na een stukje naar voren schuiven?
	const FVector Fwd = GetActorForwardVector();
	if (RoomAlong(-Fwd, FFBodyPose::ProneBehind) + RoomAlong(Fwd, 200.f) - 36.f >= FFBodyPose::ProneBehind) WantStance = 2;
}

void AFFCharacter::ServerSetLean_Implementation(int8 Wish) { LeanWish = FMath::Clamp<int8>(Wish, -1, 1); }

void AFFCharacter::OnRep_Prone()
{
	if (UFFMovement* M = Cast<UFFMovement>(GetCharacterMovement())) M->ApplyProxyProne(bProne);
}

// ------------------------------------------------------------------ houding

/** Testen zonder toetsen: ff.Houding <0 staan|1 hurken|2 liggen> <leunen -1|0|1> <3e persoon 0|1> */
static FAutoConsoleCommandWithWorldAndArgs GHoudingCmd(TEXT("ff.Houding"), TEXT("Houding van de eigen speler: <0-2> <-1..1> <3e persoon 0/1>"),
	FConsoleCommandWithWorldAndArgsDelegate::CreateLambda([](const TArray<FString>& Args, UWorld* World)
	{
		const APlayerController* PC = World ? World->GetFirstPlayerController() : nullptr;
		if (AFFCharacter* C = PC ? Cast<AFFCharacter>(PC->GetPawn()) : nullptr)
		{
			C->SetTestPose(Args.Num() > 0 ? FCString::Atoi(*Args[0]) : 0, Args.Num() > 1 ? FCString::Atoi(*Args[1]) : 0);
			if (Args.Num() > 2) C->SetFirstPerson(FCString::Atoi(*Args[2]) == 0);
		}
	}));

void AFFCharacter::SetTestPose(int32 Stance, int32 InLean)
{
	WantStance = FMath::Clamp(Stance, 0, 2);
	TestLean = static_cast<int8>(FMath::Clamp(InLean, -1, 1));
}

FVector AFFCharacter::GetFeet() const
{
	return GetActorLocation() - FVector(0.f, 0.f, GetCapsuleComponent()->GetScaledCapsuleHalfHeight());
}

FFBodyPose AFFCharacter::GetPose() const
{
	FFBodyPose P;
	P.Low = Low; P.Lean = Lean; P.Yaw = GetActorRotation().Yaw;
	return P;
}

FVector AFFCharacter::GetPawnViewLocation() const { return GetPose().Eye(GetFeet()); }

/** Vrije ruimte vlak boven de grond in deze richting, gerekend vanaf het midden van de speler. */
float AFFCharacter::RoomAlong(const FVector& Dir, float Max) const
{
	const float R = 18.f;
	const FVector From = GetFeet() + FVector(0.f, 0.f, 40.f);
	FHitResult Hit;
	FCollisionQueryParams Q(SCENE_QUERY_STAT(FFRuimte), false, this);
	return GetWorld()->SweepSingleByChannel(Hit, From, From + Dir * (Max - R), FQuat::Identity, ECC_Camera, FCollisionShape::MakeSphere(R), Q) ? Hit.Distance + R : Max;
}

/** Eigen speler: toetsen omzetten naar een houding. */
void AFFCharacter::UpdateStanceInput(float Dt)
{
	const APlayerController* PC = Cast<APlayerController>(Controller);
	UFFMovement* M = Cast<UFFMovement>(GetCharacterMovement());
	if (!PC || !M) return;
	if (bInputBlocked) bJumpHeld = false;
	if (Arena->IsOn())                       // geen houdingen: Q/E en LB/RB wisselen hier van wapen
	{
		M->bHoldJump = bJumpHeld;
		return;
	}
	if (bInputBlocked) { bCrouchKeyHeld = false; PadCrouchTime = -1.f; }
	if (PadCrouchTime >= 0.f)
	{
		PadCrouchTime += Dt;
		if (PadCrouchTime > 0.3f) { PadCrouchTime = -1.f; PronePressed(); }
	}
	const int32 Want = WantStance == 0 && bCrouchKeyHeld ? 1 : WantStance;
	M->bWantsToCrouch = Want > 0;
	M->bWantsToProne = Want == 2;

	int8 Wish = 0;
	if (!bInputBlocked && !bDead)
	{
		Wish = TestLean;
		if (PC->IsInputKeyDown(EKeys::E) || PC->IsInputKeyDown(EKeys::Gamepad_RightShoulder)) Wish += 1;
		if (PC->IsInputKeyDown(EKeys::Q) || PC->IsInputKeyDown(EKeys::Gamepad_LeftShoulder)) Wish -= 1;
	}
	Wish = FMath::Clamp<int8>(Wish, -1, 1);
	if (Wish != LeanWish) { LeanWish = Wish; if (!HasAuthority()) ServerSetLean(Wish); }

	// Liggend: benen niet door een muur laten steken. Eerst naar voren schuiven, en als
	// dat niet kan niet verder draaien.
	if (bProne)
	{
		const FRotator CR = Controller->GetControlRotation();
		const auto Behind = [this](float Yaw) { return RoomAlong(-FRotator(0.f, Yaw, 0.f).Vector(), FFBodyPose::ProneBehind); };
		const float Now = Behind(CR.Yaw);
		if (Now < FFBodyPose::ProneBehind - 2.f)
		{
			AddMovementInput(GetActorForwardVector(), 1.f);
			if (Now < FFBodyPose::ProneBehind - 15.f && Now < Behind(LastYaw)) Controller->SetControlRotation(FRotator(CR.Pitch, LastYaw, CR.Roll));
		}
	}
	LastYaw = Controller->GetControlRotation().Yaw;
}

/** Overal (server, jijzelf, anderen): vloeiend naar de gevraagde houding. */
void AFFCharacter::UpdatePose(float Dt)
{
	const float Target = bProne ? 2.f : (bIsCrouched ? 1.f : 0.f);
	Low = FMath::FInterpConstantTo(Low, Target, Dt, (Low > 1.f || bProne) ? 2.2f : 5.f);

	float Want = (bProne || bDead || !GetCharacterMovement()->IsMovingOnGround() || (bSprinting && GetVelocity().Size2D() > 50.f)) ? 0.f : float(LeanWish);
	if (Want != 0.f)
	{
		// Zit er een muur naast je, dan leun je maar zo ver als past
		FFBodyPose Upright = GetPose();
		Upright.Lean = 0.f;
		const FVector From = Upright.Eye(GetFeet());
		FHitResult Hit;
		FCollisionQueryParams Q(SCENE_QUERY_STAT(FFLeunen), false, this);
		if (GetWorld()->SweepSingleByChannel(Hit, From, From + GetActorRightVector() * Want * FFBodyPose::LeanSide, FQuat::Identity, ECC_Camera, FCollisionShape::MakeSphere(16.f), Q))
		{
			Want *= FMath::Clamp((Hit.Distance - 2.f) / FFBodyPose::LeanSide, 0.f, 1.f);
		}
	}
	Lean = FMath::FInterpConstantTo(Lean, Want, Dt, 5.f);
}

void AFFCharacter::ReloadPressed()
{
	if (Arena->IsOn()) { Arena->Next(); return; }      // niets te herladen: volgend wapen
	if (!bDead && !bReloading) ServerReload();
}

void AFFCharacter::ToggleView()
{
	bFirstPerson = !bFirstPerson;
	UpdateViewMode();
}

// ------------------------------------------------------------------ schieten

void AFFCharacter::Kick(float Degrees)
{
	if (Controller)
	{
		FRotator CR = Controller->GetControlRotation();
		CR.Pitch += Degrees * (bAiming ? 0.6f : 1.f);
		CR.Yaw += FMath::FRandRange(-0.25f, 0.25f) * Degrees;
		Controller->SetControlRotation(CR);
	}
	RecoilPitch = 1.f;
}

void AFFCharacter::TryFireOnce()
{
	if (Arena->IsOn()) { Arena->TryFire(); return; }
	const FFWeaponDef& D = FFWeapons::Get(WeaponId);
	const double Now = GetWorld()->GetTimeSeconds();
	if (Now - LastShotTime < D.Interval || bReloading || AmmoMag <= 0 || bSprinting) return;
	LastShotTime = Now;

	FVector Eye; FRotator Rot;
	GetActorEyesViewPoint(Eye, Rot);
	if (Controller) Rot = Controller->GetControlRotation();
	const int32 Seed = FMath::Rand();
	ServerFire(Eye, Rot.Vector(), bAiming, Seed);

	// Terugslag (alleen lokaal; de server rekent met de kijkrichting van het schot)
	if (Controller)
	{
		FRotator CR = Controller->GetControlRotation();
		CR.Pitch += D.Kick * (bAiming ? 0.6f : 1.f) * (bProne ? 0.6f : 1.f);   // liggend steunt het wapen op de grond
		CR.Yaw += FMath::FRandRange(-0.25f, 0.25f) * D.Kick;
		Controller->SetControlRotation(CR);
	}
	RecoilPitch = 1.f;
}

void AFFCharacter::ServerFire_Implementation(FVector_NetQuantize100 Start, FVector_NetQuantizeNormal Dir, bool bAim, int32 Seed)
{
	if (bDead || bReloading || AmmoMag <= 0 || Arena->IsOn()) return;
	const FFWeaponDef& D = FFWeapons::Get(WeaponId);
	const double Now = GetWorld()->GetTimeSeconds();
	if (Now - ServerLastShotTime < D.Interval * 0.8) return;          // te snel = weggooien
	FVector Eye; FRotator Rot;
	GetActorEyesViewPoint(Eye, Rot);
	if (FVector::Dist(Eye, Start) > 200.f) Start = Eye;                // onwaarschijnlijk beginpunt
	ServerLastShotTime = Now;
	AmmoMag--;

	// Spreiding: zelfde zaadje als de client, zodat de lijnen overeenkomen.
	FRandomStream RS(Seed);
	float Spread = bAim ? D.SpreadAim : D.SpreadHip;
	if (GetVelocity().Size2D() > 50.f) Spread *= 1.6f;
	if (!GetCharacterMovement()->IsMovingOnGround()) Spread *= 2.5f;
	if (bProne) Spread *= 0.5f;
	else if (bIsCrouched) Spread *= 0.7f;
	const FVector ShotDir = RS.VRandCone(Dir.GetSafeNormal(), FMath::DegreesToRadians(Spread));
	const FVector End = Start + ShotDir * D.Range * 100.f;

	// GOK/TODO: nog geen terugspoelen van andere spelers (lag compensation);
	// op LAN met lage ping is dat bijna onmerkbaar.
	// Eerst de wereld, dan de spelers met hun echte houding (de capsule zegt niets over
	// liggen of leunen).
	FCollisionQueryParams Q(SCENE_QUERY_STAT(FFShot), true, this);
	for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It) Q.AddIgnoredActor(*It);
	FHitResult Hit;
	const bool bHit = GetWorld()->LineTraceSingleByChannel(Hit, Start, End, ECC_Pawn, Q);
	float Best = bHit ? Hit.Distance : D.Range * 100.f;
	AFFCharacter* Victim = nullptr;
	bool bHead = false;
	for (TActorIterator<AFFCharacter> It(GetWorld()); It; ++It)
	{
		float Dist; bool bThisHead;
		if (*It == this || It->bDead || !It->GetPose().RayHits(Start, ShotDir, It->GetFeet(), Dist, bThisHead) || Dist >= Best) continue;
		Best = Dist; Victim = *It; bHead = bThisHead;
	}
	const FVector HitPoint = Start + ShotDir * Best;
	MulticastShotFx(HitPoint);

	if (Victim)
	{
		const int32 Dmg = FFWeapons::DamageAt(WeaponId, Best / 100.f, bHead);
		AFFPlayerState* VPS = Victim->GetPlayerState<AFFPlayerState>();
		AFFPlayerState* MPS = GetPlayerState<AFFPlayerState>();
		const bool bTeammate = VPS && MPS && VPS->Team == MPS->Team;
		if (!Victim->bDead && !bTeammate)
		{
			Victim->ServerApplyHit(Controller, Dmg, bHead);
			ClientHitConfirm(bHead);
		}
	}
}

bool AFFCharacter::ServerApplyHit(AController* InstigatorController, int32 Damage, bool bHeadshot)
{
	if (bDead || !HasAuthority()) return false;
	AFFPlayerState* Attacker = InstigatorController ? InstigatorController->GetPlayerState<AFFPlayerState>() : nullptr;
	AFFPlayerState* Me = GetPlayerState<AFFPlayerState>();
	// Friendly fire uit (GOK, zelfde als Godot-versie).
	if (Attacker && Me && Attacker != Me && Attacker->Team == Me->Team) return false;

	const int32 Real = FMath::Min(Damage, Health);
	Health -= Real;
	if (Attacker && Attacker != Me) Attacker->DamageDealt += Real;
	if (Me) Me->DamageTaken += Real;
	ClientGotHit();

	if (Health <= 0)
	{
		bDead = true;
		OnRep_Dead();
		if (AFFGameMode* GM = GetWorld()->GetAuthGameMode<AFFGameMode>())
		{
			const AFFCharacter* KillerPawn = InstigatorController ? Cast<AFFCharacter>(InstigatorController->GetPawn()) : nullptr;
			GM->OnPlayerKilled(GetController(), InstigatorController, KillerPawn ? KillerPawn->WeaponId : FName("rifle"), bHeadshot);
		}
		return true;
	}
	return false;
}

void AFFCharacter::ServerReload_Implementation()
{
	const FFWeaponDef& D = FFWeapons::Get(WeaponId);
	if (bDead || Arena->IsOn() || bReloading || AmmoMag >= D.Mag || AmmoReserve <= 0) return;
	bReloading = true;
	GetWorldTimerManager().SetTimer(ReloadTimer, this, &AFFCharacter::FinishReload, D.Reload, false);
}

void AFFCharacter::FinishReload()
{
	const FFWeaponDef& D = FFWeapons::Get(WeaponId);
	const int32 Need = D.Mag - AmmoMag;
	const int32 Take = FMath::Min(Need, AmmoReserve);
	AmmoMag += Take;
	AmmoReserve -= Take;
	bReloading = false;
}

void AFFCharacter::MulticastShotFx_Implementation(FVector_NetQuantize End)
{
	if (GetNetMode() == NM_DedicatedServer) return;
	PlayShotFx(End);
}

FVector AFFCharacter::FlashMuzzle()
{
	FxTimer = 0.05f;
	if (MuzzleLight) MuzzleLight->SetIntensity(4000.f);
	UStaticMeshComponent* Flash = (IsLocalHuman() && bFirstPerson) ? MuzzleFlashFP : MuzzleFlashTP;
	if (!Flash) return GetPawnViewLocation();
	Flash->SetVisibility(true);
	Flash->SetRelativeRotation(FRotator(0.f, 0.f, FMath::FRandRange(0.f, 360.f)));
	return Flash->GetComponentLocation();
}

void AFFCharacter::PlayShotFx(const FVector& End)
{
	const FVector Start = FlashMuzzle();
	if (Tracer)
	{
		const FVector Delta = End - Start;
		const float Len = Delta.Size();
		if (Len > 150.f)
		{
			// Korte lichtstreep halverwege, geen hele laser
			const FVector Dir = Delta / Len;
			const FVector Mid = Start + Dir * FMath::Min(Len * 0.5f, 1500.f);
			Tracer->SetWorldLocationAndRotation(Mid, Dir.Rotation());
			Tracer->SetWorldScale3D(FVector(FMath::Min(Len * 0.3f, 600.f) / 100.f, 0.012f, 0.012f));
			Tracer->SetVisibility(true);
		}
	}
}

void AFFCharacter::ClientHitConfirm_Implementation(bool bHeadshot)
{
	HitMarker = 1.f;
	bLastHitHead = bHeadshot;
}

void AFFCharacter::ClientGotHit_Implementation()
{
	DamageFlash = 1.f;
}

void AFFCharacter::OnRep_Dead()
{
	if (bDead)
	{
		GetCapsuleComponent()->SetCollisionEnabled(ECollisionEnabled::NoCollision);
		GetCharacterMovement()->DisableMovement();
		bFireHeld = false;
		bAiming = false;
		// Simpel "neervallen": lichaam kantelen naar achteren
		// (of blijven liggen als je al lag)
		if (BodyRoot && !bProne)
		{
			BodyRoot->SetRelativeRotation(FRotator(85.f, 0.f, 0.f));
			BodyRoot->SetRelativeLocation(FVector(20.f, 0.f, -GetCapsuleComponent()->GetScaledCapsuleHalfHeight() + 15.f));
		}
		else if (Upper) Upper->SetRelativeRotation(FRotator(0.f, 0.f, 12.f));
		if (IsLocalHuman())
		{
			bFirstPerson = false;
			UpdateViewMode();
		}
	}
}

// ------------------------------------------------------------------ tick

void AFFCharacter::Tick(float Dt)
{
	Super::Tick(Dt);

	if (HasAuthority())
	{
		const float Target = bDead ? 0.f : (bSprinting ? SprintSpeed : WalkSpeed);
		GetCharacterMovement()->MaxWalkSpeed = Target;
	}
	else if (IsLocalHuman())
	{
		GetCharacterMovement()->MaxWalkSpeed = bSprinting ? SprintSpeed : WalkSpeed;
	}
	if (IsLocalHuman() && !bDead) UpdateStanceInput(Dt);
	UpdatePose(Dt);
	if (!Arena->IsOn() && ((IsLocalHuman() && bAiming) || (LeanWish != 0 && !bSprinting))) GetCharacterMovement()->MaxWalkSpeed = FMath::Min(GetCharacterMovement()->MaxWalkSpeed, AimSpeed);

	if (GetNetMode() == NM_DedicatedServer) return;

	// Wapenmodel bijwerken als de server een ander wapen gaf
	if (BuiltWeapon != WeaponId) BuildWeaponModels();

	// Automatisch vuur
	if (IsLocalHuman() && bFireHeld && FFWeapons::Get(WeaponId).bAuto) TryFireOnce();

	// Zoom
	if (IsLocalHuman())
	{
		// Camera op de ogen van deze houding; bij leunen kantelt het beeld een beetje mee
		const float LeanNow = GetPose().LeanNow(), Lying = FMath::Clamp(Low - 1.f, 0.f, 1.f);
		const FVector Eye = GetPawnViewLocation();
		FPCamera->SetWorldLocation(Eye);
		Arm->SetWorldLocation(Eye);
		Arm->SocketOffset = FVector(0.f, 75.f * (1.f + 2.f * FMath::Min(0.f, LeanNow)), 8.f + 35.f * Lying);   // links leunen = linkerschouder
		if (APlayerController* PC = Cast<APlayerController>(Controller))
		{
			FRotator CR = PC->GetControlRotation();
			CR.Roll = FFBodyPose::LeanRoll * LeanNow;
			PC->SetControlRotation(CR);
			if (PC->PlayerCameraManager)
			{
				// Liggend kun je minder ver omhoog en omlaag kijken
				PC->PlayerCameraManager->ViewPitchMax = FMath::Lerp(85.f, 45.f, Lying);
				PC->PlayerCameraManager->ViewPitchMin = FMath::Lerp(-85.f, -30.f, Lying);
			}
		}
		const float TargetFov = bAiming ? FFWeapons::Get(WeaponId).ZoomFov : BaseFov;
		FPCamera->SetFieldOfView(FMath::FInterpTo(FPCamera->FieldOfView, TargetFov, Dt, 14.f));
		TPCamera->SetFieldOfView(FMath::FInterpTo(TPCamera->FieldOfView, bAiming ? TargetFov + 15.f : BaseFov - 5.f, Dt, 10.f));
		// Wapen naar het midden bij richten
		const FVector Hip(30.f, 13.f, -15.f), Ads(26.f, 0.f, -8.5f);
		const FVector Cur = FPWeaponRoot->GetRelativeLocation();
		FVector Want = bAiming ? Ads : Hip;
		Want.X -= RecoilPitch * 3.f;
		FPWeaponRoot->SetRelativeLocation(FMath::VInterpTo(Cur, Want, Dt, 16.f));
		FPWeaponRoot->SetRelativeRotation(FRotator(RecoilPitch * 4.f, 0.f, 0.f));
		RecoilPitch = FMath::FInterpTo(RecoilPitch, 0.f, Dt, 12.f);
		// Sluipschutter: wapen verbergen als je door de kijker kijkt
		if (WeaponId == "sniper") FPWeaponRoot->SetVisibility(!(bAiming && FPCamera->FieldOfView < 30.f), true);
		HitMarker = FMath::Max(0.f, HitMarker - Dt * 3.f);
		DamageFlash = FMath::Max(0.f, DamageFlash - Dt * 2.f);
	}

	// Effecten uit
	if (FxTimer > 0.f)
	{
		FxTimer -= Dt;
		if (FxTimer <= 0.f)
		{
			if (MuzzleLight) MuzzleLight->SetIntensity(0.f);
			if (MuzzleFlashFP) MuzzleFlashFP->SetVisibility(false);
			if (MuzzleFlashTP) MuzzleFlashTP->SetVisibility(false);
			if (Tracer) Tracer->SetVisibility(false);
		}
	}

	if (bDead || !LegL) return;

	AnimateBody(Dt);
}

// ------------------------------------------------------------------ animatie

/** Simpele procedurele animatie: lopen, hurken, liggen, kruipen, leunen en richten. */
void AFFCharacter::AnimateBody(float Dt)
{
	const float Speed = GetVelocity().Size2D();
	const float Lying = FMath::Clamp(Low - 1.f, 0.f, 1.f);
	const float Crouched = FMath::Clamp(Low, 0.f, 1.f) * (1.f - Lying);
	const float L = GetPose().LeanNow();
	const float Move = FMath::Clamp(Speed / WalkSpeed, 0.f, 1.5f) * (1.f - Lying);
	WalkPhase += Dt * Speed / (Lying > 0.5f ? 20.f : 55.f);
	const float Wave = FMath::Sin(WalkPhase);
	const float Swing = Wave * 32.f * Move;
	const float AimPitch = FRotator::NormalizeAxis(GetBaseAimRotation().Pitch);

	// Lichaam: voeten op de grond, liggend voorover met de heup achter je
	const float Half = GetCapsuleComponent()->GetScaledCapsuleHalfHeight();
	// Heup zo hoog dat de voorste voet op de grond blijft, onderweg naar liggen op de knieen
	constexpr float ThighLen = 45.f, FootLen = 49.5f, KneeRest = 10.f;
	const float Down = FMath::Clamp(Low, 0.f, 1.f);
	const float Still = 1.f - FMath::Clamp(Speed / 100.f, 0.f, 1.f);     // stil = op een knie, lopend = door de knieen
	const float KneelHeight = FootLen + ThighLen * FMath::Cos(FMath::DegreesToRadians(86.f * Down));
	float HipHeight = FMath::Lerp(95.f - 37.f * Down, KneelHeight, Still * Down);
	HipHeight = FMath::Lerp(HipHeight, 17.f, FMath::SmoothStep(0.f, 0.9f, Lying));
	const float Over = 90.f * Lying * (1.25f - 0.25f * Lying);            // voorover, iets sneller dan de heup zakt
	const FRotator BodyRot(-Over, 0.f, 0.f);
	const FVector HipAt(-46.f * Lying, 13.f * L, HipHeight);
	BodyRoot->SetRelativeRotation(BodyRot);
	BodyRoot->SetRelativeLocation(FVector(0.f, 0.f, -Half) + HipAt - BodyRot.RotateVector(FVector(0.f, 0.f, 95.f)));

	// Benen: hoeken vanaf recht omlaag, positief = naar achteren
	const float OnKnee = FMath::RadiansToDegrees(FMath::Acos(FMath::Clamp((HipHeight - KneeRest) / ThighLen, 0.f, 1.f)));
	const float Crawl = FMath::Clamp(Speed / 70.f, 0.f, 1.f) * Lying;
	const auto Leg = [&](USceneComponent* Thigh, USceneComponent* Shin, float Side, float S)
	{
		float T = Side * Swing, K = T + FMath::Max(0.f, S) * 45.f * Move;
		// Hurken: lopend door beide knieen, stil met links voor en rechts op de knie
		const float LowT = FMath::Lerp(T - 62.f, Side < 0.f ? -86.f : OnKnee, Still);
		const float LowK = FMath::Lerp(K + 43.f, Side < 0.f ? 0.f : 100.f, Still);
		T = FMath::Lerp(T, LowT, Down);
		K = FMath::Lerp(K, LowK, FMath::Pow(Down, 0.6f));               // voet eerst optillen, dan zakken
		// Liggen: beide knieen op de grond en dan naar achteren schuiven
		T = FMath::Lerp(T, OnKnee, FMath::SmoothStep(0.f, 0.35f, Lying));
		K = FMath::Lerp(K, 100.f, FMath::SmoothStep(0.f, 0.15f, Lying));
		const float Pull = FMath::Max(0.f, S) * Crawl;                   // kruipen: om en om optrekken
		// Leunen: de ene voet blijft staan, de andere stapt opzij
		const float LeanRoll = L * Side < 0.f ? 8.f * L : 0.f;
		Thigh->SetRelativeLocation(FVector(0.f, 11.f * Side, 95.f));
		Thigh->SetRelativeRotation(FRotator(Over - T, 0.f, LeanRoll - Side * (8.f * Lying + 48.f * Pull)));
		Shin->SetRelativeRotation(FRotator(T - K, 0.f, Side * 70.f * Pull));
	};
	Leg(LegL, KneeL, -1.f, -Wave);
	Leg(LegR, KneeR, 1.f, Wave);

	// Bovenlijf: opzij bij leunen, borst iets van de grond bij liggen
	Upper->SetRelativeRotation(FRotator(14.f * Lying, 0.f, 24.f * L));
	Torso->SetRelativeRotation(FRotator((AimPitch * 0.25f + 8.f * Crouched * (1.f - Still)) * (1.f - Lying), 0.f, 0.f));
	Head->SetRelativeRotation(FRotator(AimPitch * 0.6f + 76.f * Lying, 0.f, -8.f * L));
	TPWeaponRoot->SetRelativeLocationAndRotation(FVector(24.f, 8.f, 37.f), FRotator(AimPitch, 0.f, 0.f));
	if (bSprinting && Move > 0.5f && Lying <= 0.f) TPWeaponRoot->SetRelativeRotation(FRotator(-30.f, -30.f, 0.f));   // loop omlaag, voor de borst

	const FQuat Yaw = GetActorQuat();
	if (Lying > 0.f)
	{
		// Liggend: wapen voor je op de grond
		const FVector Gun = GetFeet() + Yaw.RotateVector(FVector(42.f, 9.f, 26.f));
		const FQuat GunRot = Yaw * FRotator(AimPitch, 0.f, 0.f).Quaternion();
		TPWeaponRoot->SetWorldLocationAndRotation(FMath::Lerp(TPWeaponRoot->GetComponentLocation(), Gun, Lying), FQuat::Slerp(TPWeaponRoot->GetComponentQuat(), GunRot, FMath::Min(1.f, Lying * 4.f)));
	}

	// Handen aan het wapen: bovenarm en onderarm, elleboog naar buiten en omlaag.
	// Links ook iets naar voren, anders zakt die arm in de borst.
	constexpr float UpperLen = 29.f, ForeLen = 29.f;
	const FVector GripR(0.f, 0.f, -5.f), GripL(16.f, -2.f, -2.f);
	const auto OnGun = [&](const FVector& Grip) { return TPWeaponRoot->GetComponentLocation() + TPWeaponRoot->GetComponentQuat().RotateVector(Grip); };
	// Wapen nooit verder weg dan de linkerhand kan komen
	const FVector Far = OnGun(GripL) - ArmL->GetComponentLocation();
	const float TooFar = Far.Size() - (UpperLen + ForeLen - 1.f);
	if (TooFar > 0.f) TPWeaponRoot->SetWorldLocation(TPWeaponRoot->GetComponentLocation() - Far.GetSafeNormal() * TooFar);
	const auto Reach = [&](USceneComponent* A, USceneComponent* Elbow, const FVector& Grip, const FVector& Hint)
	{
		const FVector To = OnGun(Grip) - A->GetComponentLocation();
		const FVector Dir = To.GetSafeNormal();
		const float Dist = FMath::Clamp(float(To.Size()), 5.f, UpperLen + ForeLen - 0.5f);
		const float Along = (UpperLen * UpperLen - ForeLen * ForeLen + Dist * Dist) / (2.f * Dist);
		const FVector Out = FVector::VectorPlaneProject(Yaw.RotateVector(Hint), Dir).GetSafeNormal();
		const FVector Joint = Dir * Along + Out * FMath::Sqrt(FMath::Max(0.f, UpperLen * UpperLen - Along * Along));
		A->SetWorldRotation(FRotationMatrix::MakeFromZX(-Joint, Yaw.GetForwardVector()).ToQuat());
		Elbow->SetWorldRotation(FRotationMatrix::MakeFromZX(Joint - Dir * Dist, Yaw.GetForwardVector()).ToQuat());
	};
	Reach(ArmR, ElbowR, GripR, FVector(-0.3f, 0.8f, -0.4f));
	Reach(ArmL, ElbowL, GripL, FVector(0.4f, -1.f, -0.4f));
}

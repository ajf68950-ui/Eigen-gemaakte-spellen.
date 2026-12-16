#include "FFCharacter.h"
#include "FFGameMode.h"
#include "FFPlayerState.h"
#include "FFPlayerController.h"
#include "FFWeapons.h"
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
#include "TimerManager.h"

static constexpr float CapsuleHalf = 92.f;
static constexpr float WalkSpeed = 420.f;
static constexpr float SprintSpeed = 640.f;
static constexpr float AimSpeed = 250.f;

AFFCharacter::AFFCharacter()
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
}

void AFFCharacter::BeginPlay()
{
	Super::BeginPlay();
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
	Torso = Pivot(this, BodyRoot, FVector(0.f, 0.f, 95.f));
	Part(Torso, CubeMesh, FVector(0, 0, 4), FVector(22, 36, 12), R0, "pants", false);        // heup
	Part(Torso, CubeMesh, FVector(0, 0, 30), FVector(24, 40, 46), R0, "jacket", false);      // romp
	Part(Torso, CubeMesh, FVector(0, 0, 9), FVector(25, 39, 5), R0, "belt", false);          // riem
	Part(Torso, CubeMesh, FVector(0, 0, 33), FVector(31, 43, 34), R0, "vest", false);        // vest
	Part(Torso, CubeMesh, FVector(16, -9, 26), FVector(5, 10, 13), R0, "vest", false);       // magazijntassen
	Part(Torso, CubeMesh, FVector(16, 3, 26), FVector(5, 10, 13), R0, "vest", false);
	Part(Torso, CubeMesh, FVector(-17, 0, 35), FVector(8, 28, 28), R0, "vest", false);       // rugzakje

	Head = Pivot(this, BodyRoot, FVector(0.f, 0.f, 152.f));
	Part(Head, CylMesh, FVector(0, 0, 0), FVector(11, 11, 12), R0, "skin", false);           // nek
	Part(Head, SphereMesh, FVector(1, 0, 13), FVector(21, 19, 25), R0, "skin", false);       // hoofd
	Part(Head, CubeMesh, FVector(10, 0, 14), FVector(2, 12, 2.5f), R0, "brow", false);        // wenkbrauwlijn
	Part(Head, SphereMesh, FVector(0, 0, 20), FVector(27, 25, 21), R0, "helmet", false);     // helm
	Part(Head, SphereMesh, FVector(0, 0, 21), FVector(28.5f, 26.5f, 20), R0, "net", false);  // net over de helm
	Part(Head, CylMesh, FVector(1, 0, 22), FVector(22, 21, 5), R0, "cap", false);            // pet
	Part(Head, CubeMesh, FVector(13, 0, 20), FVector(11, 15, 1.5f), R0, "cap", false);       // klep

	for (int32 Side = -1; Side <= 1; Side += 2)
	{
		USceneComponent* Shoulder = Pivot(this, BodyRoot, FVector(0.f, 25.f * Side, 145.f));
		Part(Shoulder, SphereMesh, FVector(0, 0, -2), FVector(14, 14, 14), R0, "jacket", false);
		Part(Shoulder, CylMesh, FVector(0, 0, -15), FVector(11.5f, 11.5f, 30), R0, "jacket", false);
		Part(Shoulder, CylMesh, FVector(0, 0, -42), FVector(10, 10, 27), R0, "jacket", false);
		Part(Shoulder, SphereMesh, FVector(0, 0, -58), FVector(9, 8, 11), R0, "hands", false);
		(Side < 0 ? ArmL : ArmR) = Shoulder;
	}

	// Wapen in de handen (3e persoon, voor anderen)
	TPWeaponRoot = Pivot(this, BodyRoot, FVector(20.f, 12.f, 132.f));

	// Mondingsvuur + licht (kort zichtbaar na een schot)
	MuzzleLight = NewObject<UPointLightComponent>(this);
	MuzzleLight->SetupAttachment(BodyRoot);
	MuzzleLight->SetRelativeLocation(FVector(80.f, 12.f, 140.f));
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
		if (Id == "pistol")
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
	Color("flash", FLinearColor(8.f, 5.f, 1.5f));
	UpdateViewMode();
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
	const bool bLocal = IsLocallyControlled();
	const bool bFP = bLocal && bFirstPerson;
	FPCamera->SetActive(bFP);
	TPCamera->SetActive(!bFP);
	for (UStaticMeshComponent* C : BodyParts) if (C) C->SetOwnerNoSee(bFP);
	for (UStaticMeshComponent* C : WeaponParts)
	{
		if (!C) continue;
		C->SetHiddenInGame(!bFP);
		if (C == MuzzleFlashFP) C->SetVisibility(false);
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
	PIC->BindAction("Fire", IE_Pressed, this, &AFFCharacter::FirePressed);
	PIC->BindAction("Fire", IE_Released, this, &AFFCharacter::FireReleased);
	PIC->BindAction("Aim", IE_Pressed, this, &AFFCharacter::AimPressed);
	PIC->BindAction("Aim", IE_Released, this, &AFFCharacter::AimReleased);
	PIC->BindAction("Sprint", IE_Pressed, this, &AFFCharacter::SprintPressed);
	PIC->BindAction("Sprint", IE_Released, this, &AFFCharacter::SprintReleased);
	PIC->BindAction("Crouch", IE_Pressed, this, &AFFCharacter::CrouchPressed);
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

void AFFCharacter::JumpPressed() { if (!bInputBlocked && !bDead) Jump(); }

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
	if (bDead) return;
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
	if (bDead || bInputBlocked) return;
	if (bIsCrouched) UnCrouch(); else Crouch();
}

void AFFCharacter::ReloadPressed() { if (!bDead && !bReloading) ServerReload(); }

void AFFCharacter::ToggleView()
{
	bFirstPerson = !bFirstPerson;
	UpdateViewMode();
}

// ------------------------------------------------------------------ schieten

void AFFCharacter::TryFireOnce()
{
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
		CR.Pitch += D.Kick * (bAiming ? 0.6f : 1.f);
		CR.Yaw += FMath::FRandRange(-0.25f, 0.25f) * D.Kick;
		Controller->SetControlRotation(CR);
	}
	RecoilPitch = 1.f;
}

void AFFCharacter::ServerFire_Implementation(FVector_NetQuantize100 Start, FVector_NetQuantizeNormal Dir, bool bAim, int32 Seed)
{
	if (bDead || bReloading || AmmoMag <= 0) return;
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
	if (bIsCrouched) Spread *= 0.7f;
	const FVector ShotDir = RS.VRandCone(Dir.GetSafeNormal(), FMath::DegreesToRadians(Spread));
	const FVector End = Start + ShotDir * D.Range * 100.f;

	// GOK/TODO: nog geen terugspoelen van andere spelers (lag compensation);
	// op LAN met lage ping is dat bijna onmerkbaar.
	FCollisionQueryParams Q(SCENE_QUERY_STAT(FFShot), true, this);
	FHitResult Hit;
	const bool bHit = GetWorld()->LineTraceSingleByChannel(Hit, Start, End, ECC_Pawn, Q);
	const FVector HitPoint = bHit ? FVector(Hit.ImpactPoint) : End;
	MulticastShotFx(HitPoint);

	if (AFFCharacter* Victim = bHit ? Cast<AFFCharacter>(Hit.GetActor()) : nullptr)
	{
		const float Feet = Victim->GetActorLocation().Z - Victim->GetCapsuleComponent()->GetScaledCapsuleHalfHeight();
		const float Height = Victim->GetCapsuleComponent()->GetScaledCapsuleHalfHeight() * 2.f;
		const bool bHead = (HitPoint.Z - Feet) > FFWeapons::HeadHeight * (Height / (CapsuleHalf * 2.f));
		const int32 Dmg = FFWeapons::DamageAt(WeaponId, Hit.Distance / 100.f, bHead);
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
	if (bDead || bReloading || AmmoMag >= D.Mag || AmmoReserve <= 0) return;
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

void AFFCharacter::PlayShotFx(const FVector& End)
{
	FxTimer = 0.05f;
	if (MuzzleLight) MuzzleLight->SetIntensity(4000.f);
	UStaticMeshComponent* Flash = (IsLocallyControlled() && bFirstPerson) ? MuzzleFlashFP : MuzzleFlashTP;
	if (Flash)
	{
		Flash->SetVisibility(true);
		Flash->SetRelativeRotation(FRotator(0.f, 0.f, FMath::FRandRange(0.f, 360.f)));
	}
	if (Tracer && Flash)
	{
		const FVector Start = Flash->GetComponentLocation();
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
		if (BodyRoot) BodyRoot->SetRelativeRotation(FRotator(-85.f, 0.f, 0.f));
		if (BodyRoot) BodyRoot->SetRelativeLocation(FVector(-20.f, 0.f, -CapsuleHalf + 15.f));
		if (IsLocallyControlled())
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
		const float Target = bDead ? 0.f : (bIsCrouched ? 200.f : (bSprinting ? SprintSpeed : WalkSpeed));
		GetCharacterMovement()->MaxWalkSpeed = Target;
	}
	else if (IsLocallyControlled())
	{
		GetCharacterMovement()->MaxWalkSpeed = bSprinting ? SprintSpeed : WalkSpeed;
	}
	if (IsLocallyControlled() && bAiming) GetCharacterMovement()->MaxWalkSpeed = FMath::Min(GetCharacterMovement()->MaxWalkSpeed, AimSpeed);

	if (GetNetMode() == NM_DedicatedServer) return;

	// Wapenmodel bijwerken als de server een ander wapen gaf
	if (BuiltWeapon != WeaponId) BuildWeaponModels();

	// Automatisch vuur
	if (IsLocallyControlled() && bFireHeld && FFWeapons::Get(WeaponId).bAuto) TryFireOnce();

	// Zoom
	if (IsLocallyControlled())
	{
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

	// Simpele procedurele animatie: lopen, hurken, richten.
	const float Speed = GetVelocity().Size2D();
	const float Move = FMath::Clamp(Speed / WalkSpeed, 0.f, 1.5f);
	WalkPhase += Dt * Speed / 55.f;
	CrouchBlend = FMath::FInterpTo(CrouchBlend, bIsCrouched ? 1.f : 0.f, Dt, 10.f);
	const float Swing = FMath::Sin(WalkPhase) * 32.f * Move;
	const float Hip = 70.f * CrouchBlend;
	const float Knee = -110.f * CrouchBlend;
	LegL->SetRelativeRotation(FRotator(Hip + Swing, 0.f, 0.f));
	LegR->SetRelativeRotation(FRotator(Hip - Swing, 0.f, 0.f));
	KneeL->SetRelativeRotation(FRotator(Knee - FMath::Max(0.f, -FMath::Sin(WalkPhase)) * 45.f * Move, 0.f, 0.f));
	KneeR->SetRelativeRotation(FRotator(Knee - FMath::Max(0.f, FMath::Sin(WalkPhase)) * 45.f * Move, 0.f, 0.f));

	// Lichaam omlaag bij hurken, zodat de voeten op de grond blijven
	const float Half = GetCapsuleComponent()->GetScaledCapsuleHalfHeight();
	const float Drop = 37.f * CrouchBlend;
	BodyRoot->SetRelativeLocation(FVector(0.f, 0.f, -Half - Drop + (CapsuleHalf - Half)));
	BodyRoot->SetRelativeRotation(FRotator::ZeroRotator);
	LegL->SetRelativeLocation(FVector(0.f, -11.f, 95.f));
	LegR->SetRelativeLocation(FVector(0.f, 11.f, 95.f));

	const float AimPitch = FRotator::NormalizeAxis(GetBaseAimRotation().Pitch);
	Torso->SetRelativeRotation(FRotator(AimPitch * 0.25f + 8.f * CrouchBlend, 0.f, 0.f));
	Head->SetRelativeRotation(FRotator(AimPitch * 0.6f, 0.f, 0.f));
	ArmR->SetRelativeRotation(FRotator(72.f + AimPitch, 0.f, -10.f));
	ArmL->SetRelativeRotation(FRotator(80.f + AimPitch, 0.f, 25.f));
	TPWeaponRoot->SetRelativeRotation(FRotator(AimPitch, 0.f, 0.f));
	if (bSprinting && Move > 0.5f)
	{
		ArmR->SetRelativeRotation(FRotator(40.f + Swing * 0.5f, 0.f, -10.f));
		TPWeaponRoot->SetRelativeRotation(FRotator(-30.f, 30.f, 0.f));
	}
}

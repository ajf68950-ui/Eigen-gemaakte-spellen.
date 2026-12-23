#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Character.h"
#include "FFTypes.h"
#include "FFCharacter.generated.h"

class UCameraComponent;
class USpringArmComponent;
class UStaticMeshComponent;
class UStaticMesh;
class UMaterialInterface;
class UPointLightComponent;

/**
 * De soldaat. Server-authoritative: de server beslist over schade, munitie
 * en dood. Lichaam = opgebouwd uit gladde basisvormen (fase 1, nog geen
 * skeletmesh). 1e persoon / 3e persoon over de schouder wisselen met V.
 */
UCLASS()
class FRONTLINEFORGE_API AFFCharacter : public ACharacter
{
	GENERATED_BODY()

public:
	AFFCharacter();
	virtual void BeginPlay() override;
	virtual void Tick(float DeltaSeconds) override;
	virtual void SetupPlayerInputComponent(UInputComponent* PlayerInputComponent) override;
	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const override;
	virtual void PossessedBy(AController* NewController) override;
	virtual void OnRep_PlayerState() override;
	virtual void OnRep_Controller() override;

	void SetFirstPerson(bool bOn) { bFirstPerson = bOn; UpdateViewMode(); }

	/** Uiterlijk uit de PlayerState toepassen (kleuren, helm, vest...). */
	void ApplyLook();
	/** Wapen uit de PlayerState zetten (alleen server roept dit aan bij spawn). */
	void ServerInitWeapon(FName WeaponId);

	// ---- Status (voor de HUD) ----
	UPROPERTY(ReplicatedUsing = OnRep_Dead) bool bDead = false;
	UPROPERTY(Replicated) int32 Health = 100;
	UPROPERTY(Replicated) FName WeaponId = "rifle";
	UPROPERTY(Replicated) int32 AmmoMag = 30;
	UPROPERTY(Replicated) int32 AmmoReserve = 90;
	UPROPERTY(Replicated) bool bReloading = false;
	UPROPERTY(Replicated) bool bSprinting = false;
	bool IsAiming() const { return bAiming; }
	bool IsFirstPerson() const { return bFirstPerson; }
	float GetHitMarkerAlpha() const { return HitMarker; }
	bool WasLastHitHeadshot() const { return bLastHitHead; }
	float GetDamageFlash() const { return DamageFlash; }

	/** Server: schade toepassen. Geeft true als dit dodelijk was. */
	bool ServerApplyHit(AController* InstigatorController, int32 Damage, bool bHeadshot);

	/** Kijkgevoeligheid (uit de instellingen). */
	float MouseSensitivity = 1.f;
	float PadSensitivity = 1.f;
	bool bInvertY = false;
	float BaseFov = 90.f;

	/** Bewegingsinput blokkeren (menu open). */
	bool bInputBlocked = false;

protected:
	// ---- Input ----
	void MoveForward(float V);
	void MoveRight(float V);
	void Turn(float V);
	void LookUp(float V);
	void TurnRate(float V);
	void LookUpRate(float V);
	void FirePressed();
	void FireReleased();
	void AimPressed();
	void AimReleased();
	void SprintPressed();
	void SprintReleased();
	void CrouchPressed();
	void ReloadPressed();
	void ToggleView();
	void JumpPressed();

	void TryFireOnce();

	UFUNCTION(Server, Reliable)
	void ServerFire(FVector_NetQuantize100 Start, FVector_NetQuantizeNormal Dir, bool bAim, int32 Seed);
	UFUNCTION(Server, Reliable)
	void ServerReload();
	UFUNCTION(Server, Reliable)
	void ServerSetSprint(bool bOn);
	UFUNCTION(NetMulticast, Unreliable)
	void MulticastShotFx(FVector_NetQuantize End);
	UFUNCTION(Client, Reliable)
	void ClientHitConfirm(bool bHeadshot);
	UFUNCTION(Client, Unreliable)
	void ClientGotHit();
	UFUNCTION()
	void OnRep_Dead();

	void FinishReload();
	void PlayShotFx(const FVector& End);
	void UpdateViewMode();
	void BuildBody();
	void BuildWeaponModels();
	UStaticMeshComponent* Part(USceneComponent* Parent, UStaticMesh* InMesh, const FVector& Loc, const FVector& Scale, const FRotator& Rot, FName ColorKey, bool bFirstPersonOnly);
	UMaterialInterface* Color(FName Key, const FLinearColor& C);

	UPROPERTY(VisibleAnywhere) TObjectPtr<UCameraComponent> FPCamera;
	UPROPERTY(VisibleAnywhere) TObjectPtr<USpringArmComponent> Arm;
	UPROPERTY(VisibleAnywhere) TObjectPtr<UCameraComponent> TPCamera;
	UPROPERTY(VisibleAnywhere) TObjectPtr<USceneComponent> BodyRoot;
	UPROPERTY(VisibleAnywhere) TObjectPtr<USceneComponent> FPWeaponRoot;
	UPROPERTY() TObjectPtr<USceneComponent> TPWeaponRoot;
	UPROPERTY() TObjectPtr<USceneComponent> LegL;
	UPROPERTY() TObjectPtr<USceneComponent> LegR;
	UPROPERTY() TObjectPtr<USceneComponent> KneeL;
	UPROPERTY() TObjectPtr<USceneComponent> KneeR;
	UPROPERTY() TObjectPtr<USceneComponent> ArmL;
	UPROPERTY() TObjectPtr<USceneComponent> ArmR;
	UPROPERTY() TObjectPtr<USceneComponent> Torso;
	UPROPERTY() TObjectPtr<USceneComponent> Head;
	UPROPERTY() TObjectPtr<UPointLightComponent> MuzzleLight;
	UPROPERTY() TObjectPtr<UStaticMeshComponent> MuzzleFlashFP;
	UPROPERTY() TObjectPtr<UStaticMeshComponent> MuzzleFlashTP;
	UPROPERTY() TObjectPtr<UStaticMeshComponent> Tracer;
	UPROPERTY() TArray<TObjectPtr<UStaticMeshComponent>> BodyParts;
	UPROPERTY() TArray<TObjectPtr<UStaticMeshComponent>> WeaponParts;
	UPROPERTY() TMap<FName, TObjectPtr<UMaterialInterface>> ColorCache;

	UPROPERTY() TObjectPtr<UStaticMesh> CubeMesh;
	UPROPERTY() TObjectPtr<UStaticMesh> CylMesh;
	UPROPERTY() TObjectPtr<UStaticMesh> SphereMesh;
	UPROPERTY() TObjectPtr<UMaterialInterface> BaseMat;

	bool bFirstPerson = true;
	bool bAiming = false;
	bool bFireHeld = false;
	double LastShotTime = -100.0;
	double ServerLastShotTime = -100.0;
	float WalkPhase = 0.f;
	float FxTimer = 0.f;
	float HitMarker = 0.f;
	float DamageFlash = 0.f;
	float RecoilPitch = 0.f;
	bool bLastHitHead = false;
	float CrouchBlend = 0.f;
	FName BuiltWeapon = NAME_None;
	FTimerHandle ReloadTimer;
};

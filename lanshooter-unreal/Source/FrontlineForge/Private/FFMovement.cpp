#include "FFMovement.h"
#include "FFBodyPose.h"
#include "FFCharacter.h"
#include "FFArena.h"
#include "Components/CapsuleComponent.h"
#include "Engine/World.h"

/** Een zet van de client, met de wens om te liggen erbij. */
class FFSavedMove : public FSavedMove_Character
{
	typedef FSavedMove_Character Super;
public:
	bool bSavedWantsToProne = false;
	bool bSavedHoldJump = false;

	virtual void Clear() override { Super::Clear(); bSavedWantsToProne = bSavedHoldJump = false; }

	virtual uint8 GetCompressedFlags() const override
	{
		return Super::GetCompressedFlags() | (bSavedWantsToProne ? FLAG_Custom_0 : 0) | (bSavedHoldJump ? FLAG_Custom_1 : 0);
	}

	virtual bool CanCombineWith(const FSavedMovePtr& NewMove, ACharacter* InCharacter, float MaxDelta) const override
	{
		if (bSavedWantsToProne != static_cast<const FFSavedMove*>(NewMove.Get())->bSavedWantsToProne) return false;
		if (bSavedHoldJump || static_cast<const FFSavedMove*>(NewMove.Get())->bSavedHoldJump) return false;
		return Super::CanCombineWith(NewMove, InCharacter, MaxDelta);
	}

	virtual void SetMoveFor(ACharacter* C, float InDeltaTime, FVector const& NewAccel, FNetworkPredictionData_Client_Character& ClientData) override
	{
		Super::SetMoveFor(C, InDeltaTime, NewAccel, ClientData);
		if (const UFFMovement* M = Cast<UFFMovement>(C->GetCharacterMovement()))
		{
			bSavedWantsToProne = M->bWantsToProne;
			bSavedHoldJump = M->bHoldJump;
		}
	}
};

class FFPredictionData : public FNetworkPredictionData_Client_Character
{
	typedef FNetworkPredictionData_Client_Character Super;
public:
	explicit FFPredictionData(const UCharacterMovementComponent& M) : Super(M) {}
	virtual FSavedMovePtr AllocateNewMove() override { return FSavedMovePtr(new FFSavedMove()); }
};

FNetworkPredictionData_Client* UFFMovement::GetPredictionData_Client() const
{
	if (!ClientPredictionData)
	{
		UFFMovement* Mutable = const_cast<UFFMovement*>(this);
		Mutable->ClientPredictionData = new FFPredictionData(*this);
	}
	return ClientPredictionData;
}

void UFFMovement::UpdateFromCompressedFlags(uint8 Flags)
{
	Super::UpdateFromCompressedFlags(Flags);
	bWantsToProne = (Flags & FSavedMove_Character::FLAG_Custom_0) != 0;
	bHoldJump = (Flags & FSavedMove_Character::FLAG_Custom_1) != 0;
}

// ------------------------------------------------------------------ Overdrive

bool UFFMovement::InOverdrive() const
{
	const AFFCharacter* C = Cast<AFFCharacter>(CharacterOwner);
	return C && C->Arena && C->Arena->IsOn();
}

float UFFMovement::GetGravityZ() const { return InOverdrive() ? -FFOD::Gravity : Super::GetGravityZ(); }

bool UFFMovement::ShouldLimitAirControl(float DeltaTime, const FVector& FallAcceleration) const
{
	return !InOverdrive() && Super::ShouldLimitAirControl(DeltaTime, FallAcceleration);
}

/**
 * Snelle beweging: vlot op gang op de grond, en in de lucht je vaart houden en
 * bijsturen. Draait gelijk op server en eigen client (zelfde als in Godot en Unity).
 */
void UFFMovement::CalcVelocity(float Dt, float Friction, bool bFluid, float BrakingDeceleration)
{
	if (!InOverdrive())
	{
		Super::CalcVelocity(Dt, Friction, bFluid, BrakingDeceleration);
		return;
	}
	if (!HasValidData() || Dt < MIN_TICK_TIME) return;
	const bool bGround = IsMovingOnGround() && !bHoldJump;
	const FVector Dir = Acceleration.GetSafeNormal2D();
	const double Want = Dir.IsNearlyZero() ? 0.0 : GetMaxSpeed() * FMath::Clamp(AnalogInputModifier, 0.f, 1.f);
	FVector Flat(Velocity.X, Velocity.Y, 0.0);
	if (bGround)
	{
		const double Sp = Flat.Size();
		Flat = Sp > 1.0 ? Flat * (FMath::Max(0.0, Sp - FMath::Max(Sp, 300.0) * FFOD::Friction * Dt) / Sp) : FVector::ZeroVector;
	}
	const double Add = Want - (Flat | Dir);
	if (Add > 0.0 && Want > 0.0) Flat += Dir * FMath::Min(Add, (bGround ? FFOD::GroundAccel : FFOD::AirAccel) * Want * Dt);
	if (!bGround && Want > 0.0 && Flat.Size() > 50.0 && (Flat | Dir) > 0.0)
	{
		const float Turn = FRotator::NormalizeAxis(Dir.Rotation().Yaw - Flat.Rotation().Yaw), Max = FMath::RadiansToDegrees(FFOD::AirControl) * Dt;
		Flat = FRotator(0.f, FMath::Clamp(Turn, -Max, Max), 0.f).RotateVector(Flat);
	}
	Flat = Flat.GetClampedToMaxSize(FFOD::MaxSpeed);
	Velocity.X = Flat.X;
	Velocity.Y = Flat.Y;
}

float UFFMovement::GetMaxSpeed() const
{
	const float Base = Super::GetMaxSpeed();
	const AFFCharacter* C = Cast<AFFCharacter>(CharacterOwner);
	if (InOverdrive()) return FFOD::Speed * (C->Arena->Has(FFOD::Turbo) ? FFOD::TurboSpeed : 1.f);
	return C && C->bProne && IsMovingOnGround() ? FMath::Min(Base, 90.f) : Base;
}

void UFFMovement::UpdateCharacterStateBeforeMovement(float DeltaSeconds)
{
	AFFCharacter* C = Cast<AFFCharacter>(CharacterOwner);
	const bool bOwnState = C && C->GetLocalRole() != ROLE_SimulatedProxy;
	if (bOwnState && bHoldJump && IsMovingOnGround() && InOverdrive())
	{
		Velocity.Z = FMath::Max(Velocity.Z, double(FFOD::Jump));
		SetMovementMode(MOVE_Falling);
	}
	if (bOwnState && C->bProne)
	{
		if (!bWantsToProne || !bWantsToCrouch) LeaveProne();
		// Zolang opstaan niet past, blijf je liggen: de engine mag dan ook niet uit de hurk.
		if (C->bProne) bWantsToCrouch = true;
	}
	Super::UpdateCharacterStateBeforeMovement(DeltaSeconds);
	if (bOwnState && !C->bProne && bWantsToProne && IsCrouching() && IsMovingOnGround()) EnterProne();
}

void UFFMovement::EnterProne()
{
	AFFCharacter* C = CastChecked<AFFCharacter>(CharacterOwner);
	UCapsuleComponent* Cap = C->GetCapsuleComponent();
	const float Old = Cap->GetUnscaledCapsuleHalfHeight();
	Cap->SetCapsuleSize(Cap->GetUnscaledCapsuleRadius(), FFBodyPose::ProneHalf);
	// Voeten op dezelfde plek houden
	UpdatedComponent->MoveComponent(FVector(0.f, 0.f, FFBodyPose::ProneHalf - Old), UpdatedComponent->GetComponentQuat(), false, nullptr, MOVECOMP_NoFlags, ETeleportType::TeleportPhysics);
	bForceNextFloorCheck = true;
	C->bProne = true;
}

void UFFMovement::LeaveProne()
{
	AFFCharacter* C = CastChecked<AFFCharacter>(CharacterOwner);
	UCapsuleComponent* Cap = C->GetCapsuleComponent();
	const float New = GetCrouchedHalfHeight(), Up = New - Cap->GetUnscaledCapsuleHalfHeight();
	FCollisionQueryParams Params(SCENE_QUERY_STAT(FFOpstaan), false, CharacterOwner);
	FCollisionResponseParams Response;
	InitCollisionParams(Params, Response);
	const FVector At = UpdatedComponent->GetComponentLocation() + FVector(0.f, 0.f, Up + 1.f);
	const FCollisionShape Shape = FCollisionShape::MakeCapsule(Cap->GetUnscaledCapsuleRadius() - 1.f, New - 1.f);
	if (GetWorld()->OverlapBlockingTestByChannel(At, FQuat::Identity, UpdatedComponent->GetCollisionObjectType(), Shape, Params, Response)) return;
	UpdatedComponent->MoveComponent(FVector(0.f, 0.f, Up), UpdatedComponent->GetComponentQuat(), false, nullptr, MOVECOMP_NoFlags, ETeleportType::TeleportPhysics);
	Cap->SetCapsuleSize(Cap->GetUnscaledCapsuleRadius(), New);
	bForceNextFloorCheck = true;
	C->bProne = false;
}

void UFFMovement::ApplyProxyProne(bool bProne)
{
	UCapsuleComponent* Cap = CharacterOwner ? CharacterOwner->GetCapsuleComponent() : nullptr;
	if (!Cap) return;
	if (bProne) Cap->SetCapsuleSize(Cap->GetUnscaledCapsuleRadius(), FFBodyPose::ProneHalf);
	else if (CharacterOwner->bIsCrouched) Cap->SetCapsuleSize(Cap->GetUnscaledCapsuleRadius(), GetCrouchedHalfHeight());
	bShrinkProxyCapsule = true;
	AdjustProxyCapsuleSize();
}

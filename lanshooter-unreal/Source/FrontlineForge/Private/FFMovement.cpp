#include "FFMovement.h"
#include "FFBodyPose.h"
#include "FFCharacter.h"
#include "Components/CapsuleComponent.h"
#include "Engine/World.h"

/** Een zet van de client, met de wens om te liggen erbij. */
class FFSavedMove : public FSavedMove_Character
{
	typedef FSavedMove_Character Super;
public:
	bool bSavedWantsToProne = false;

	virtual void Clear() override { Super::Clear(); bSavedWantsToProne = false; }

	virtual uint8 GetCompressedFlags() const override
	{
		return Super::GetCompressedFlags() | (bSavedWantsToProne ? FLAG_Custom_0 : 0);
	}

	virtual bool CanCombineWith(const FSavedMovePtr& NewMove, ACharacter* InCharacter, float MaxDelta) const override
	{
		if (bSavedWantsToProne != static_cast<const FFSavedMove*>(NewMove.Get())->bSavedWantsToProne) return false;
		return Super::CanCombineWith(NewMove, InCharacter, MaxDelta);
	}

	virtual void SetMoveFor(ACharacter* C, float InDeltaTime, FVector const& NewAccel, FNetworkPredictionData_Client_Character& ClientData) override
	{
		Super::SetMoveFor(C, InDeltaTime, NewAccel, ClientData);
		if (const UFFMovement* M = Cast<UFFMovement>(C->GetCharacterMovement())) bSavedWantsToProne = M->bWantsToProne;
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
}

float UFFMovement::GetMaxSpeed() const
{
	const float Base = Super::GetMaxSpeed();
	const AFFCharacter* C = Cast<AFFCharacter>(CharacterOwner);
	return C && C->bProne && IsMovingOnGround() ? FMath::Min(Base, 90.f) : Base;
}

void UFFMovement::UpdateCharacterStateBeforeMovement(float DeltaSeconds)
{
	AFFCharacter* C = Cast<AFFCharacter>(CharacterOwner);
	const bool bOwnState = C && C->GetLocalRole() != ROLE_SimulatedProxy;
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

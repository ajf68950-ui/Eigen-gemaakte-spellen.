#pragma once

#include "CoreMinimal.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "FFMovement.generated.h"

/**
 * Beweging met liggen erbij. Liggen is hurken met een nog lagere capsule; de wens
 * reist mee met elke zet (custom flag 0), zodat client en server hetzelfde doen.
 */
UCLASS()
class FRONTLINEFORGE_API UFFMovement : public UCharacterMovementComponent
{
	GENERATED_BODY()

public:
	/** Wil liggen. Werkt alleen samen met bWantsToCrouch. */
	bool bWantsToProne = false;

	virtual float GetMaxSpeed() const override;
	virtual void UpdateCharacterStateBeforeMovement(float DeltaSeconds) override;
	virtual void UpdateFromCompressedFlags(uint8 Flags) override;
	virtual class FNetworkPredictionData_Client* GetPredictionData_Client() const override;

	/** Andere spelers op de client: capsule gelijk maken met wat de server zegt. */
	void ApplyProxyProne(bool bProne);

private:
	void EnterProne();
	void LeaveProne();
};

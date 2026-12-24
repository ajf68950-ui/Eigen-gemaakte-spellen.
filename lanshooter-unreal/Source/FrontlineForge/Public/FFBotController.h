#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Controller.h"
#include "FFBotController.generated.h"

class AFFCharacter;
class AFFOverdriveMode;

/** Bestuurt een bot. Heeft alleen een PlayerState nodig; het denken zit in FFBotBrain. */
UCLASS(NotPlaceable)
class FRONTLINEFORGE_API AFFBotController : public AController
{
	GENERATED_BODY()

public:
	virtual void PostInitializeComponents() override;
};

/** Zoekt spullen, loopt routes en vecht. Werkt op elke controller (ook voor de zelftest). */
struct FFBotBrain
{
	void Think(AFFOverdriveMode* Mode, AController* C, AFFCharacter* Me, double Now, float Dt);

private:
	FVector Fight(AFFOverdriveMode* Mode, AFFCharacter* Me, AFFCharacter* Enemy, FVector Move, double Now, float Dt);
	FVector Goal(AFFOverdriveMode* Mode, const AFFCharacter* Me, const AFFCharacter* Enemy, double Now) const;
	static FName BestWeapon(const AFFCharacter* Me, float Dist);

	TWeakObjectPtr<AFFCharacter> Body;      // nieuw lijf = opnieuw beginnen
	TWeakObjectPtr<AFFCharacter> Enemy;
	TArray<FVector> Path;
	int32 At = 0;
	FRotator View = FRotator::ZeroRotator;
	FVector Last = FVector::ZeroVector;
	double NextLook = 0.0, SeenAt = 0.0, Since = -1.0, NextThink = 0.0, NextStrafe = 0.0, NextShot = 0.0;
	float Strafe = 1.f, Stuck = 0.f;
	bool bVisible = false;
};

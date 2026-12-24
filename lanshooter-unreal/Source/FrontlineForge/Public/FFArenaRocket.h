#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "FFArenaRocket.generated.h"

/** Raket uit de Hamer. De server beweegt en laat ontploffen, clients vliegen dezelfde lijn mee. */
UCLASS(NotPlaceable)
class FRONTLINEFORGE_API AFFArenaRocket : public AActor
{
	GENERATED_BODY()

public:
	AFFArenaRocket();
	virtual void Tick(float DeltaSeconds) override;
	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const override;

	UPROPERTY(Replicated) FVector_NetQuantize10 Vel;

	// ---- alleen server ----
	TWeakObjectPtr<AController> Shooter;
	TWeakObjectPtr<class AFFCharacter> ShooterPawn;
	bool bTriple = false;
	double DieAt = 0.0;

private:
	bool bBuilt = false;
	float Trail = 0.1f;        // eerste rook pas een paar meter verder, niet voor je gezicht
};

#pragma once

#include "CoreMinimal.h"
#include "FFGameState.h"
#include "FFOverdriveState.generated.h"

class AFFOverdriveFx;
class AFFPlayerState;

/** Stand van een Overdrive-ronde. Bestaat dit object, dan is de modus Overdrive. */
UCLASS()
class FRONTLINEFORGE_API AFFOverdriveState : public AFFGameState
{
	GENERATED_BODY()

public:
	virtual void BeginPlay() override;
	virtual void EndPlay(const EEndPlayReason::Type Reason) override;
	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const override;

	UPROPERTY(Replicated) bool bSudden = false;        // gelijke stand: volgende frag wint
	UPROPERTY(Replicated) float PauseUntil = 0.f;      // servertijd; > 0 = eindstand in beeld

	bool IsPaused() const { return PauseUntil > 0.f; }
	/** Spelers op volgorde van de stand. */
	TArray<AFFPlayerState*> Ranking() const;

	UFUNCTION(NetMulticast, Reliable)
	void MulticastBoom(FVector_NetQuantize At);

	UPROPERTY() TObjectPtr<AFFOverdriveFx> Fx;
};

#pragma once

#include "CoreMinimal.h"
#include "FFGameState.h"
#include "FFGoals.h"
#include "FFGoalState.generated.h"

class AFFGoal;
class AFFOverdriveFx;

/** Laatste Team: vrij rondlopen, ronde bezig, even pauze. De andere modi staan altijd op Running. */
enum class EFFGoalPhase : uint8 { Warmup, Running, Pause };

/** Stand van Redding, Vlaggenroof, Zones en Laatste Team. Bestaat dit object, dan speel je een van die modi. */
UCLASS()
class FRONTLINEFORGE_API AFFGoalState : public AFFGameState
{
	GENERATED_BODY()

public:
	virtual void BeginPlay() override;
	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const override;

	UPROPERTY(Replicated) FName Mode = "redding";
	UPROPERTY(Replicated) uint8 Phase = 1;             // EFFGoalPhase

	EFFGoalPhase GetPhase() const { return static_cast<EFFGoalPhase>(Phase); }
	const FFModeInfo& Info() const;
	/** Alle doelen in de map. */
	TArray<AFFGoal*> Goals() const;

	/** Melding midden in beeld. Team = voor wie het goed nieuws is (0 = niemand in het bijzonder). */
	UFUNCTION(NetMulticast, Reliable)
	void MulticastNews(const FString& Text, uint8 Team);

	UPROPERTY() TObjectPtr<AFFOverdriveFx> Fx;
};

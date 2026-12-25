#pragma once

#include "CoreMinimal.h"
#include "GameFramework/PlayerState.h"
#include "FFTypes.h"
#include "FFPlayerState.generated.h"

/** Team, wapenkeuze, uiterlijk en stats van een speler (voor het scorebord). */
UCLASS()
class FRONTLINEFORGE_API AFFPlayerState : public APlayerState
{
	GENERATED_BODY()

public:
	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const override;
	virtual void CopyProperties(APlayerState* PlayerState) override;

	UPROPERTY(Replicated, BlueprintReadOnly) uint8 Team = 0;
	UPROPERTY(Replicated, BlueprintReadOnly) FName WeaponId = "rifle";
	UPROPERTY(ReplicatedUsing = OnRep_Look, BlueprintReadOnly) FFFCharacterLook Look;

	UPROPERTY(Replicated, BlueprintReadOnly) int32 Kills = 0;
	UPROPERTY(Replicated, BlueprintReadOnly) int32 Deaths = 0;
	UPROPERTY(Replicated, BlueprintReadOnly) int32 Headshots = 0;
	UPROPERTY(Replicated, BlueprintReadOnly) int32 DamageDealt = 0;
	UPROPERTY(Replicated, BlueprintReadOnly) int32 DamageTaken = 0;
	/** Geredde mensen, gescoorde vlaggen, veroverde zones of overleefde rondes. */
	UPROPERTY(Replicated, BlueprintReadOnly) int32 Goals = 0;

	UFUNCTION()
	void OnRep_Look();

	void ResetStats();
};

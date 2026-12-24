#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "FFArenaItem.generated.h"

/** Iets om op te pakken in Overdrive. De server beslist, elke client tekent zelf het model. */
UCLASS(NotPlaceable)
class FRONTLINEFORGE_API AFFArenaItem : public AActor
{
	GENERATED_BODY()

public:
	AFFArenaItem();
	virtual void Tick(float DeltaSeconds) override;
	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const override;

	UPROPERTY(Replicated) FName Kind;
	UPROPERTY(Replicated) bool bActive = false;
	/** Plek waar steeds een andere powerup verschijnt. */
	UPROPERTY(Replicated) bool bRandom = false;

	void ServerSet(FName InKind, bool bInActive);

	// ---- alleen server ----
	double RespawnAt = 0.0;
	double ExpireAt = 0.0;       // > 0: gevallen spul, verdwijnt vanzelf
	int32 DropAmmo = 0;
	float DropPower = 0.f;

private:
	void Rebuild(class AFFOverdriveFx* Fx);

	UPROPERTY() TObjectPtr<USceneComponent> Spin;
	UPROPERTY() TArray<TObjectPtr<class UStaticMeshComponent>> Parts;
	FName BuiltKind;
	bool bShown = false;
	float Phase = 0.f;
};

#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Actor.h"
#include "FFGoals.h"
#include "FFGoal.generated.h"

class AFFOverdriveFx;
class AFFPlayerState;
class UMaterialInterface;
class UStaticMeshComponent;

/**
 * Een doel in de map: vermiste, ophaalpunt, vlag of zone. De server beslist,
 * elke client tekent en beweegt zelf het model.
 */
UCLASS(NotPlaceable)
class FRONTLINEFORGE_API AFFGoal : public AActor
{
	GENERATED_BODY()

public:
	AFFGoal();
	virtual void Tick(float DeltaSeconds) override;
	virtual void GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const override;

	UPROPERTY(Replicated) uint8 Kind = 0;               // EFFGoalKind
	UPROPERTY(Replicated) uint8 State = 0;              // EFFGoalState
	UPROPERTY(Replicated) uint8 Team = 0;               // 0 = van niemand
	UPROPERTY(Replicated) uint8 Sub = 0;                // zone 0 = A; vermiste 0 zit, 1 ligt, 2 hurkt
	UPROPERTY(Replicated) uint8 Look = 0;               // welke kleren
	UPROPERTY(Replicated) float Radius = 0.f;
	/** 0..1. Zone: van -1 (Team 2) tot +1 (Team 1). */
	UPROPERTY(Replicated) float Progress = 0.f;
	UPROPERTY(Replicated) FVector_NetQuantize10 Pos;
	UPROPERTY(Replicated) float Yaw = 0.f;
	/** Drager van de vlag, of wie de vermiste helpt of meeneemt. */
	UPROPERTY(Replicated) TObjectPtr<AFFPlayerState> Who;

	EFFGoalKind GetKind() const { return static_cast<EFFGoalKind>(Kind); }
	EFFGoalState GetState() const { return static_cast<EFFGoalState>(State); }
	void SetState(EFFGoalState S) { State = static_cast<uint8>(S); }
	FString Letter() const { return FString::Chr(static_cast<TCHAR>(TEXT('A') + Sub)); }

	// ---- alleen server ----
	FVector Home = FVector::ZeroVector;
	TArray<FVector> Trail;       // spoor van de redder
	double Timer = 0.0;
	int32 Spot = -1;
	bool bFound = false;

private:
	void Build(AFFOverdriveFx* Fx);
	void BuildPerson(AFFOverdriveFx* Fx);
	void BuildFlag(AFFOverdriveFx* Fx);
	void Paint(AFFOverdriveFx* Fx);
	void TickPerson(AFFOverdriveFx* Fx, float Dt);
	void TickFlag(float Dt);
	UStaticMeshComponent* Add(AFFOverdriveFx* Fx, USceneComponent* Parent, uint8 Shape, const FVector& Loc, const FVector& Size, UMaterialInterface* M, const FRotator& Rot = FRotator::ZeroRotator);
	USceneComponent* Joint(USceneComponent* Parent, const FVector& Loc);

	UPROPERTY() TArray<TObjectPtr<UStaticMeshComponent>> Painted;    // krijgen de teamkleur
	UPROPERTY() TArray<TObjectPtr<USceneComponent>> Joints;
	float Angles[10] = {};       // huidige hoeken van het lichaam (graden) en de heuphoogte
	int32 PaintedFor = -1;
	bool bBuilt = false;
	float WalkPhase = 0.f;
	float Speed = 0.f;
	double NextCall = 0.0;
	double WaveUntil = 0.0;
};

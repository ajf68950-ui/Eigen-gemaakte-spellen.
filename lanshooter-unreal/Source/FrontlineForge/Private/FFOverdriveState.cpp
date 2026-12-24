#include "FFOverdriveState.h"
#include "FFOverdriveFx.h"
#include "FFPlayerState.h"
#include "FFWeapons.h"
#include "Engine/World.h"
#include "Net/UnrealNetwork.h"

void AFFOverdriveState::BeginPlay()
{
	Super::BeginPlay();
	FFWeapons::bOverdrive = true;
	if (GetNetMode() != NM_DedicatedServer) Fx = GetWorld()->SpawnActor<AFFOverdriveFx>();
}

void AFFOverdriveState::EndPlay(const EEndPlayReason::Type Reason)
{
	FFWeapons::bOverdrive = false;
	Super::EndPlay(Reason);
}

void AFFOverdriveState::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME(AFFOverdriveState, bSudden);
	DOREPLIFETIME(AFFOverdriveState, PauseUntil);
}

TArray<AFFPlayerState*> AFFOverdriveState::Ranking() const
{
	TArray<AFFPlayerState*> L;
	for (APlayerState* P : PlayerArray)
	{
		AFFPlayerState* F = Cast<AFFPlayerState>(P);
		if (F && F->Team != 0) L.Add(F);
	}
	L.StableSort([](const AFFPlayerState& A, const AFFPlayerState& B) { return A.Kills != B.Kills ? A.Kills > B.Kills : A.Deaths < B.Deaths; });
	return L;
}

void AFFOverdriveState::MulticastBoom_Implementation(FVector_NetQuantize At)
{
	if (Fx) Fx->Boom(At);
}

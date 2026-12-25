#include "FFPlayerState.h"
#include "FFCharacter.h"
#include "Net/UnrealNetwork.h"

void AFFPlayerState::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME(AFFPlayerState, Team);
	DOREPLIFETIME(AFFPlayerState, WeaponId);
	DOREPLIFETIME(AFFPlayerState, Look);
	DOREPLIFETIME(AFFPlayerState, Kills);
	DOREPLIFETIME(AFFPlayerState, Deaths);
	DOREPLIFETIME(AFFPlayerState, Headshots);
	DOREPLIFETIME(AFFPlayerState, DamageDealt);
	DOREPLIFETIME(AFFPlayerState, DamageTaken);
	DOREPLIFETIME(AFFPlayerState, Goals);
}

void AFFPlayerState::CopyProperties(APlayerState* PlayerState)
{
	Super::CopyProperties(PlayerState);
	if (AFFPlayerState* PS = Cast<AFFPlayerState>(PlayerState))
	{
		PS->Team = Team;
		PS->WeaponId = WeaponId;
		PS->Look = Look;
	}
}

void AFFPlayerState::OnRep_Look()
{
	if (AFFCharacter* C = GetPawn<AFFCharacter>())
	{
		C->ApplyLook();
	}
}

void AFFPlayerState::ResetStats()
{
	Kills = Deaths = Headshots = DamageDealt = DamageTaken = Goals = 0;
	SetScore(0.f);
}

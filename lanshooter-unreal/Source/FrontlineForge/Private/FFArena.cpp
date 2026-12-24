#include "FFArena.h"
#include "FFCharacter.h"
#include "FFOverdriveMode.h"
#include "FFOverdriveState.h"
#include "FFOverdriveFx.h"
#include "Components/InputComponent.h"
#include "Engine/World.h"
#include "GameFramework/PlayerController.h"
#include "InputCoreTypes.h"
#include "Net/UnrealNetwork.h"

UFFArena::UFFArena()
{
	PrimaryComponentTick.bCanEverTick = true;
	SetIsReplicatedByDefault(true);
	Ammo.Init(-1, FFOD::WeaponCount);
	Ammo[0] = 999;
	PowerUntil.Init(0.f, FFOD::PowerCount);
}

void UFFArena::GetLifetimeReplicatedProps(TArray<FLifetimeProperty>& OutLifetimeProps) const
{
	Super::GetLifetimeReplicatedProps(OutLifetimeProps);
	DOREPLIFETIME_CONDITION(UFFArena, Armor, COND_OwnerOnly);
	DOREPLIFETIME_CONDITION(UFFArena, Ammo, COND_OwnerOnly);
	DOREPLIFETIME_CONDITION(UFFArena, PowerUntil, COND_OwnerOnly);
	DOREPLIFETIME(UFFArena, PowerFlags);
}

AFFCharacter* UFFArena::Char() const { return Cast<AFFCharacter>(GetOwner()); }

bool UFFArena::IsOn() const
{
	const UWorld* W = GetWorld();
	return W && W->GetGameState<AFFOverdriveState>() != nullptr;
}

float UFFArena::PowerLeft(int32 Power) const
{
	const AFFOverdriveState* GS = GetWorld() ? GetWorld()->GetGameState<AFFOverdriveState>() : nullptr;
	return GS && PowerUntil.IsValidIndex(Power) ? FMath::Max(0.f, float(PowerUntil[Power] - GS->GetServerWorldTimeSeconds())) : 0.f;
}

void UFFArena::TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction)
{
	Super::TickComponent(DeltaTime, TickType, ThisTickFunction);
	const AFFCharacter* C = Char();
	if (!C || !C->HasAuthority() || !IsOn()) return;
	const double Now = GetWorld()->GetTimeSeconds();
	History.Emplace(Now, C->GetFeet());
	int32 Old = 0;
	while (Old < History.Num() && Now - History[Old].Key > 0.5) Old++;
	if (Old > 0) History.RemoveAt(0, Old);
}

FVector UFFArena::FeetAt(double Time) const
{
	for (int32 i = History.Num() - 1; i >= 0; i--)
	{
		if (History[i].Key > Time) continue;
		if (i == History.Num() - 1) return History[i].Value;
		const double A = (Time - History[i].Key) / FMath::Max(History[i + 1].Key - History[i].Key, 1e-4);
		return FMath::Lerp(History[i].Value, History[i + 1].Value, A);
	}
	return History.Num() > 0 ? History[0].Value : Char()->GetFeet();
}

void UFFArena::ServerReset()
{
	Armor = 0;
	Ammo.Init(-1, FFOD::WeaponCount);
	Ammo[0] = 999;
	PowerUntil.Init(0.f, FFOD::PowerCount);
	SetPowerFlags(0);
}

void UFFArena::SetPowerFlags(uint8 Flags)
{
	if (PowerFlags == Flags) return;
	PowerFlags = Flags;
	OnRep_PowerFlags();
}

void UFFArena::OnRep_PowerFlags()
{
	if (AFFCharacter* C = Char()) C->DressPowers(PowerFlags);
}

// ------------------------------------------------------------------ eigen speler

void UFFArena::BindKeys(UInputComponent* PIC)
{
	PIC->BindKey(EKeys::One, IE_Pressed, this, &UFFArena::Slot<0>);
	PIC->BindKey(EKeys::Two, IE_Pressed, this, &UFFArena::Slot<1>);
	PIC->BindKey(EKeys::Three, IE_Pressed, this, &UFFArena::Slot<2>);
	PIC->BindKey(EKeys::Four, IE_Pressed, this, &UFFArena::Slot<3>);
	PIC->BindKey(EKeys::Five, IE_Pressed, this, &UFFArena::Slot<4>);
	PIC->BindKey(EKeys::Six, IE_Pressed, this, &UFFArena::Slot<5>);
	for (const FKey& K : { EKeys::MouseScrollDown, EKeys::E, EKeys::Gamepad_RightShoulder, EKeys::Gamepad_DPad_Right }) PIC->BindKey(K, IE_Pressed, this, &UFFArena::Next);
	for (const FKey& K : { EKeys::MouseScrollUp, EKeys::Q, EKeys::Gamepad_LeftShoulder, EKeys::Gamepad_DPad_Left }) PIC->BindKey(K, IE_Pressed, this, &UFFArena::Prev);
}

void UFFArena::Pick(int32 SlotIndex)
{
	AFFCharacter* C = Char();
	if (!C || !IsOn() || C->bDead || C->bInputBlocked || !Owns(SlotIndex)) return;
	const FName Id = FFOD::WeaponOrder()[SlotIndex];
	if (C->WeaponId == Id) return;
	C->WeaponId = Id;                              // meteen zichtbaar; de server bevestigt
	const double Now = GetWorld()->GetTimeSeconds();
	LocalNextFire = Now + FMath::Clamp(LocalNextFire - Now, double(FFOD::SwitchTime), 0.5);
	if (AFFOverdriveFx* Fx = AFFOverdriveFx::Get(GetWorld())) Fx->Sound2D("switch");
	ServerSwitch(Id);
}

void UFFArena::Cycle(int32 Dir)
{
	const AFFCharacter* C = Char();
	if (!C) return;
	const int32 From = FMath::Max(0, FFOD::WeaponSlot(C->WeaponId));
	for (int32 i = 1; i < FFOD::WeaponCount; i++)
	{
		const int32 S = (From + Dir * i + FFOD::WeaponCount * 2) % FFOD::WeaponCount;
		if (Owns(S) && Ammo[S] > 0) { Pick(S); return; }
	}
}

void UFFArena::TryFire()
{
	AFFCharacter* C = Char();
	const double Now = GetWorld()->GetTimeSeconds();
	if (!C || C->bDead || !C->Controller || Now < LocalNextFire) return;
	const AFFOverdriveState* GS = GetWorld()->GetGameState<AFFOverdriveState>();
	if (!GS || GS->IsPaused()) return;
	const int32 SlotIndex = FFOD::WeaponSlot(C->WeaponId);
	if (!Owns(SlotIndex)) return;
	if (Ammo[SlotIndex] <= 0)
	{
		// Leeg: vanzelf naar het beste wapen dat nog kogels heeft
		if (AFFOverdriveFx* Fx = AFFOverdriveFx::Get(GetWorld())) Fx->Sound2D("empty");
		LocalNextFire = Now + 0.3;
		for (const int32 S : { 4, 2, 3, 1, 5, 0 }) if (Owns(S) && Ammo[S] > 0) { Pick(S); break; }
		return;
	}
	const FFWeaponDef& D = FFWeapons::Get(C->WeaponId);
	const double Wait = D.Interval / (Has(FFOD::Turbo) ? FFOD::TurboFire : 1.f);
	// Doortellen vanaf het vorige moment: zo hangt de vuursnelheid niet van je fps af
	LocalNextFire = (Now - LocalNextFire < 0.05 ? LocalNextFire : Now) + Wait;
	const FRotator Rot = C->Controller->GetControlRotation();
	if (AFFOverdriveFx* Fx = AFFOverdriveFx::Get(GetWorld())) Fx->Sound2D(C->WeaponId);
	ServerShoot(C->WeaponId, C->GetPawnViewLocation(), Rot, C->IsAiming());
	C->Kick(D.Kick);
}

// ------------------------------------------------------------------ naar de server

void UFFArena::ServerShoot_Implementation(FName Weapon, FVector_NetQuantize100 Start, FRotator Rot, bool bAim)
{
	if (AFFOverdriveMode* GM = GetWorld()->GetAuthGameMode<AFFOverdriveMode>()) GM->Shoot(Char(), Weapon, Start, Rot, bAim);
}

void UFFArena::ServerSwitch_Implementation(FName Weapon)
{
	if (AFFOverdriveMode* GM = GetWorld()->GetAuthGameMode<AFFOverdriveMode>()) GM->SwitchWeapon(Char(), Weapon);
}

void UFFArena::MulticastShots_Implementation(FName Weapon, const TArray<FVector_NetQuantize>& Ends)
{
	AFFCharacter* C = Char();
	AFFOverdriveFx* Fx = AFFOverdriveFx::Get(GetWorld());
	if (!C || !Fx) return;
	const FVector From = C->FlashMuzzle();
	for (const FVector_NetQuantize& End : Ends)
	{
		Fx->Tracer(From, End);
		Fx->Puff(End, 5.f, 0.18f, FLinearColor(1.f, 0.75f, 0.4f, 0.8f), 2.f);
	}
	if (!C->IsLocalHuman()) Fx->Sound(Weapon, From);
}

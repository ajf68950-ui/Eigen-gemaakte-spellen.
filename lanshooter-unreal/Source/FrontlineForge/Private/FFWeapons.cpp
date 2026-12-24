#include "FFWeapons.h"
#include "FFOverdrive.h"

#define LOCTEXT_NAMESPACE "FFWeapons"

static TArray<FFWeaponDef> BuildList()
{
	TArray<FFWeaponDef> L;
	{
		FFWeaponDef D; D.Id = "rifle";
		D.Name = LOCTEXT("rifle", "FF-7 Aanvalsgeweer"); D.Kind = LOCTEXT("rifleK", "Aanvalsgeweer");
		D.Info = LOCTEXT("rifleI", "Allrounder voor elke afstand.");
		D.Damage = 30; D.HeadMult = 2.0f; D.Interval = 0.1f; D.bAuto = true; D.Mag = 30; D.Reserve = 90; D.Reload = 2.2f;
		D.SpreadHip = 1.6f; D.SpreadAim = 0.25f; D.FalloffStart = 35; D.FalloffEnd = 80; D.FalloffMin = 0.65f; D.Range = 200; D.ZoomFov = 55; D.Kick = 0.7f;
		L.Add(D);
	}
	{
		FFWeaponDef D; D.Id = "smg";
		D.Name = LOCTEXT("smg", "Horzel SMG"); D.Kind = LOCTEXT("smgK", "Machinepistool");
		D.Info = LOCTEXT("smgI", "Snel vuur, sterk op korte afstand.");
		D.Damage = 21; D.HeadMult = 1.8f; D.Interval = 0.065f; D.bAuto = true; D.Mag = 32; D.Reserve = 128; D.Reload = 1.8f;
		D.SpreadHip = 2.4f; D.SpreadAim = 0.9f; D.FalloffStart = 12; D.FalloffEnd = 40; D.FalloffMin = 0.5f; D.Range = 120; D.ZoomFov = 65; D.Kick = 0.45f;
		L.Add(D);
	}
	{
		FFWeaponDef D; D.Id = "sniper";
		D.Name = LOCTEXT("sniper", "Langboog .338"); D.Kind = LOCTEXT("sniperK", "Sluipschuttersgeweer");
		D.Info = LOCTEXT("sniperI", "Een headshot is genoeg. Richt met rechtermuis.");
		D.Damage = 90; D.HeadMult = 2.5f; D.Interval = 1.3f; D.bAuto = false; D.Mag = 5; D.Reserve = 20; D.Reload = 3.0f;
		D.SpreadHip = 7.0f; D.SpreadAim = 0.f; D.FalloffStart = 100; D.FalloffEnd = 300; D.FalloffMin = 0.9f; D.Range = 400; D.ZoomFov = 18; D.Kick = 3.4f;
		L.Add(D);
	}
	{
		FFWeaponDef D; D.Id = "pistol";
		D.Name = LOCTEXT("pistol", "P9 Pistool"); D.Kind = LOCTEXT("pistolK", "Pistool");
		D.Info = LOCTEXT("pistolI", "Licht en snel. Voor wie graag snel herlaadt.");
		D.Damage = 26; D.HeadMult = 2.0f; D.Interval = 0.17f; D.bAuto = false; D.Mag = 12; D.Reserve = 60; D.Reload = 1.3f;
		D.SpreadHip = 1.4f; D.SpreadAim = 0.45f; D.FalloffStart = 15; D.FalloffEnd = 45; D.FalloffMin = 0.55f; D.Range = 100; D.ZoomFov = 68; D.Kick = 1.1f;
		L.Add(D);
	}
	return L;
}

bool FFWeapons::bOverdrive = false;

static const TArray<FFWeaponDef>& Active() { return FFWeapons::bOverdrive ? FFOD::Weapons() : FFWeapons::All(); }

const TArray<FFWeaponDef>& FFWeapons::All()
{
	static const TArray<FFWeaponDef> List = BuildList();
	return List;
}

const FFWeaponDef& FFWeapons::Get(FName Id)
{
	for (const FFWeaponDef& D : Active())
	{
		if (D.Id == Id) return D;
	}
	return Active()[0];
}

bool FFWeapons::IsValid(FName Id)
{
	for (const FFWeaponDef& D : Active())
	{
		if (D.Id == Id) return true;
	}
	return false;
}

FName FFWeapons::Default() { return FName("rifle"); }

int32 FFWeapons::DamageAt(FName Id, float DistMeters, bool bHeadshot)
{
	const FFWeaponDef& D = Get(Id);
	const float T = FMath::Clamp((DistMeters - D.FalloffStart) / FMath::Max(D.FalloffEnd - D.FalloffStart, 0.01f), 0.f, 1.f);
	float Dmg = D.Damage * FMath::Lerp(1.f, D.FalloffMin, T);
	if (bHeadshot) Dmg *= D.HeadMult;
	return FMath::Max(1, FMath::RoundToInt(Dmg));
}

#undef LOCTEXT_NAMESPACE

#include "FFTypes.h"

#define LOCTEXT_NAMESPACE "FFTypes"

const TArray<FLinearColor>& FFFCharacterLook::SkinColors()
{
	static const TArray<FLinearColor> C = {
		FLinearColor(0.93f, 0.76f, 0.64f), FLinearColor(0.85f, 0.64f, 0.48f), FLinearColor(0.72f, 0.52f, 0.37f),
		FLinearColor(0.55f, 0.38f, 0.26f), FLinearColor(0.38f, 0.25f, 0.17f), FLinearColor(0.24f, 0.16f, 0.11f) };
	return C;
}

const TArray<TArray<FLinearColor>>& FFFCharacterLook::CamoSets()
{
	// Kleuren in lineaire ruimte (donker = realistisch, niet speelgoed).
	static const TArray<TArray<FLinearColor>> C = {
		{ FLinearColor(0.10f, 0.12f, 0.07f), FLinearColor(0.08f, 0.10f, 0.06f), FLinearColor(0.07f, 0.08f, 0.05f) }, // woud
		{ FLinearColor(0.36f, 0.29f, 0.19f), FLinearColor(0.30f, 0.24f, 0.16f), FLinearColor(0.24f, 0.20f, 0.13f) }, // woestijn
		{ FLinearColor(0.11f, 0.11f, 0.12f), FLinearColor(0.08f, 0.08f, 0.09f), FLinearColor(0.05f, 0.05f, 0.05f) }, // stedelijk
		{ FLinearColor(0.20f, 0.20f, 0.14f), FLinearColor(0.16f, 0.16f, 0.11f), FLinearColor(0.12f, 0.12f, 0.09f) }, // multicam
		{ FLinearColor(0.05f, 0.06f, 0.09f), FLinearColor(0.04f, 0.05f, 0.07f), FLinearColor(0.03f, 0.03f, 0.04f) }, // nacht
	};
	return C;
}

const TArray<FText>& FFFCharacterLook::CamoNames()
{
	static const TArray<FText> N = { LOCTEXT("c0", "Woud"), LOCTEXT("c1", "Woestijn"), LOCTEXT("c2", "Stedelijk"), LOCTEXT("c3", "Multicam"), LOCTEXT("c4", "Nacht") };
	return N;
}

const TArray<FText>& FFFCharacterLook::HeadgearNames()
{
	static const TArray<FText> N = { LOCTEXT("h0", "Niets"), LOCTEXT("h1", "Pet"), LOCTEXT("h2", "Helm"), LOCTEXT("h3", "Helm met net") };
	return N;
}

const TArray<FText>& FFFCharacterLook::BuildNames()
{
	static const TArray<FText> N = { LOCTEXT("b0", "Slank"), LOCTEXT("b1", "Normaal"), LOCTEXT("b2", "Breed") };
	return N;
}

void FFFCharacterLook::Sanitize()
{
	Skin = FMath::Min<uint8>(Skin, SkinColors().Num() - 1);
	Camo = FMath::Min<uint8>(Camo, CamoSets().Num() - 1);
	Headgear = FMath::Min<uint8>(Headgear, 3);
	Build = FMath::Min<uint8>(Build, 2);
}

#undef LOCTEXT_NAMESPACE

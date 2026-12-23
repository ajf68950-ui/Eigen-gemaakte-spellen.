#pragma once

#include "CoreMinimal.h"
#include "Widgets/SCompoundWidget.h"
#include "Widgets/DeclarativeSyntaxSupport.h"

class AFFPlayerController;
class SWidgetSwitcher;
class SEditableTextBox;

/**
 * Alle menu's in Slate (C++), zodat het project geen .uasset-bestanden nodig
 * heeft. Werkt met muis en met controller (D-pad/stick + A om te kiezen).
 */
namespace FFUI
{
	FSlateFontInfo Font(int32 Size, bool bBold = false);
	TSharedRef<SWidget> Button(const FText& Label, FSimpleDelegate OnClick, int32 Size = 22);
	TSharedRef<SWidget> Title(const FText& Text, int32 Size = 40);
	TSharedRef<SWidget> Panel(TSharedRef<SWidget> Content, float Opacity = 0.82f);
	const FSlateBrush* White();
	extern const FLinearColor Accent;
}

/** Basis voor alle schermen: geeft de focus door aan de eerste knop, zodat toetsenbord en controller werken. */
class SFFScreen : public SCompoundWidget
{
public:
	virtual bool SupportsKeyboardFocus() const override { return true; }
	virtual FReply OnFocusReceived(const FGeometry& MyGeometry, const FFocusEvent& InFocusEvent) override;
protected:
	/** Wisselt van pagina en houdt de focus op een zichtbare knop. */
	void ShowPage(const TSharedPtr<SWidgetSwitcher>& Pages, int32 Index);
};

/** Instellingen-pagina (hoofdmenu en pauzemenu). */
class SFFSettings : public SCompoundWidget
{
public:
	SLATE_BEGIN_ARGS(SFFSettings) {}
		SLATE_ARGUMENT(TWeakObjectPtr<AFFPlayerController>, Owner)
		SLATE_EVENT(FSimpleDelegate, OnBack)
	SLATE_END_ARGS()
	void Construct(const FArguments& Args);
private:
	TWeakObjectPtr<AFFPlayerController> Owner;
	void Changed();
};

class SFFMainMenu : public SFFScreen
{
public:
	SLATE_BEGIN_ARGS(SFFMainMenu) {}
		SLATE_ARGUMENT(TWeakObjectPtr<AFFPlayerController>, Owner)
	SLATE_END_ARGS()
	void Construct(const FArguments& Args);
private:
	void Page(int32 Index);
	TSharedRef<SWidget> BuildHome();
	TSharedRef<SWidget> BuildMultiplayer();
	TSharedRef<SWidget> BuildCharacter();
	TSharedRef<SWidget> BuildAdmin();
	TSharedRef<SWidget> OptionRow(const FText& Label, TFunction<FText()> Value, TFunction<void(int32)> Step);

	TWeakObjectPtr<AFFPlayerController> Owner;
	TSharedPtr<SWidgetSwitcher> Switcher;
	TSharedPtr<SEditableTextBox> AddressBox;
	TSharedPtr<SEditableTextBox> NameBox;
	TSharedPtr<SEditableTextBox> AdminPassBox;
	TSharedPtr<SEditableTextBox> AdminPassBox2;
	bool bAdminUnlocked = false;
	FText AdminStatus;
};

/** Team kiezen (stap 1) en wapen kiezen (stap 2) voor je het veld op gaat. */
class SFFPrematch : public SFFScreen
{
public:
	SLATE_BEGIN_ARGS(SFFPrematch) {}
		SLATE_ARGUMENT(TWeakObjectPtr<AFFPlayerController>, Owner)
	SLATE_END_ARGS()
	void Construct(const FArguments& Args);
private:
	TSharedRef<SWidget> TeamButton(uint8 Team);
	TSharedRef<SWidget> WeaponCard(int32 Index);
	TWeakObjectPtr<AFFPlayerController> Owner;
	TSharedPtr<SWidgetSwitcher> Switcher;
	TSharedPtr<SEditableTextBox> TeamNameBox;
	uint8 ChosenTeam = 0;
	FName ChosenWeapon;
};

class SFFPauseMenu : public SFFScreen
{
public:
	SLATE_BEGIN_ARGS(SFFPauseMenu) {}
		SLATE_ARGUMENT(TWeakObjectPtr<AFFPlayerController>, Owner)
	SLATE_END_ARGS()
	void Construct(const FArguments& Args);
private:
	TWeakObjectPtr<AFFPlayerController> Owner;
	TSharedPtr<SWidgetSwitcher> Switcher;
	TSharedPtr<SEditableTextBox> AdminPass;
	TSharedPtr<SEditableTextBox> AdminCmd;
};

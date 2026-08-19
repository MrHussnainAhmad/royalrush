using UnityEngine;

public static class CharacterProgress
{
    const string OwnedKeyPrefix = "RoyalRush.CharacterOwned.";
    const string SelectedCharacterKey = "RoyalRush.SelectedCharacter";

    public static string SelectedId =>
        PlayerPrefs.GetString(SelectedCharacterKey, string.Empty);

    public static bool IsOwned(CharacterDefinition character)
    {
        return character != null && character.IsValid &&
            PlayerPrefs.GetInt(OwnedKeyPrefix + character.Id, 0) == 1;
    }

    public static bool IsSelected(CharacterDefinition character)
    {
        return character != null && character.IsValid &&
            SelectedId == character.Id;
    }

    public static bool TryPurchase(CharacterDefinition character)
    {
        if (character == null || !character.IsValid)
        {
            return false;
        }

        if (IsOwned(character))
        {
            return true;
        }

        int price = character.Price;
        if (character.UsesMagicRunes)
        {
            if (!MagicRuneInventory.CanAfford(price))
            {
                return false;
            }

            // Stage ownership first; TrySpend flushes PlayerPrefs so both halves
            // of the Magic Rune purchase land together.
            PlayerPrefs.SetInt(OwnedKeyPrefix + character.Id, 1);
            if (!MagicRuneInventory.TrySpend(price))
            {
                PlayerPrefs.DeleteKey(OwnedKeyPrefix + character.Id);
                return false;
            }

            return true;
        }

        if (CoinWallet.Balance < price)
        {
            return false;
        }

        // Stage the ownership and wallet changes before the single disk flush so
        // a character purchase cannot persist only one half of the transaction.
        PlayerPrefs.SetInt(OwnedKeyPrefix + character.Id, 1);
        CoinWallet.RemoveCoins(price);
        CoinWallet.Save();
        return true;
    }

    public static bool TrySelect(CharacterDefinition character)
    {
        if (!IsOwned(character))
        {
            return false;
        }

        PlayerPrefs.SetString(SelectedCharacterKey, character.Id);
        PlayerPrefs.Save();
        return true;
    }

    public static void Unselect(CharacterDefinition character)
    {
        if (character == null || !IsSelected(character))
        {
            return;
        }

        PlayerPrefs.DeleteKey(SelectedCharacterKey);
        PlayerPrefs.Save();
    }

    public static CharacterDefinition GetSelected(CharacterDefinition[] characters)
    {
        string selectedId = SelectedId;
        if (string.IsNullOrEmpty(selectedId) || characters == null)
        {
            return null;
        }

        foreach (CharacterDefinition character in characters)
        {
            if (character != null && character.IsValid &&
                character.Id == selectedId && IsOwned(character))
            {
                return character;
            }
        }

        // A removed/renamed catalog entry should safely return the player to the
        // original King instead of leaving a permanently stale selection.
        PlayerPrefs.DeleteKey(SelectedCharacterKey);
        PlayerPrefs.Save();
        return null;
    }
}

namespace GARA.Characters
{
    // What a character is built to do in a party; shown as tags.
    public enum CharacterRole
    {
        DamageDealer,
        Assassin,
        CriticalDealer,
        Tank,
        Taunt,
        Parry,
        Support,
        Heal,
        Buff,
        Debuff,
        Flexible
    }

    public static class CharacterRoleExtensions
    {
        // Player-facing name.
        public static string DisplayName(this CharacterRole role)
        {
            return role switch
            {
                CharacterRole.DamageDealer => "Damage Dealer",
                CharacterRole.CriticalDealer => "Critical Dealer",
                _ => role.ToString()
            };
        }
    }
}

using Infrastructure.Entities;
using Infrastructure.Entities.Enums;
using LinqToDB;

namespace Infrastructure.Seed;

public static class DbInitializer
{
    public static void Initialize(LoginDb loginDb, HolidayDb holidayDb, TimeProvider clock)
    {
        CreateTables(holidayDb);
        SeedRoles(loginDb);
        HolidayRuleSetSeeder.Seed(holidayDb, clock);
        ClosedDaySeeder.Seed(holidayDb);
    }

    private static void CreateTables(HolidayDb db)
    {
        db.CreateTable<Role>(tableOptions: TableOptions.CreateIfNotExists);
        db.CreateTable<User>(tableOptions: TableOptions.CreateIfNotExists);
        db.CreateTable<HolidayRuleSet>(tableOptions: TableOptions.CreateIfNotExists);
        db.CreateTable<ClosedDay>(tableOptions: TableOptions.CreateIfNotExists);
        db.CreateTable<WorkHour>(tableOptions: TableOptions.CreateIfNotExists);
        db.CreateTable<HolidayAccount>(tableOptions: TableOptions.CreateIfNotExists);
        db.CreateTable<HolidayTransaction>(tableOptions: TableOptions.CreateIfNotExists);
        db.CreateTable<HolidayRequest>(tableOptions: TableOptions.CreateIfNotExists);
        db.CreateTable<HolidayTransferRequest>(tableOptions: TableOptions.CreateIfNotExists);
        db.CreateTable<ActivityLog>(tableOptions: TableOptions.CreateIfNotExists);
    }

    private static void SeedRoles(LoginDb db)
    {
        foreach (var role in Enum.GetValues<UserRole>())
        {
            var roleId = (int)role;
            if (!db.Roles.Any(r => r.Id == roleId))
                db.Insert(new Role { Id = roleId, Name = role.ToString() });
        }
    }
}
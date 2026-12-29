WITH added (name, type) AS (
    VALUES
        ('Restaurants', 1),
        ('Transport', 1),
        ('Beauty', 1),
        ('Subscriptions', 1),
        ('Insurance', 1),
        ('Pets', 1),
        ('Freelance', 2),
        ('Interest', 2),
        ('Refunds', 2)
),
removed AS (
    DELETE FROM "Categories" AS c
    USING added AS a
    WHERE c."Name" = a.name::citext
      AND c."Type" = a.type
      AND c."CreatedBy" = 'System'
      AND NOT EXISTS (SELECT 1 FROM "Expenses" AS e WHERE e."CategoryId" = c."Id")
      AND NOT EXISTS (SELECT 1 FROM "Incomes" AS i WHERE i."CategoryId" = c."Id")
      AND NOT EXISTS (SELECT 1 FROM "UtilityBills" AS u WHERE u."CategoryId" = c."Id")
    RETURNING c."Id"
)
UPDATE "Categories"
SET "Icon" = NULL, "Color" = NULL
WHERE "CreatedBy" = 'System'
  AND "Id" <= 15
  AND "Icon" IS NOT NULL;

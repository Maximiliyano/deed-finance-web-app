WITH defaults (name, type, icon, color) AS (
    VALUES
        ('Groceries', 1, 'fa-cart-shopping', '#22C55E'),
        ('Restaurants', 1, 'fa-utensils', '#F97316'),
        ('Transport', 1, 'fa-bus', '#3B82F6'),
        ('Car', 1, 'fa-car', '#64748B'),
        ('Utilities', 1, 'fa-bolt', '#F59E0B'),
        ('Housing', 1, 'fa-house', '#92400E'),
        ('Healthcare', 1, 'fa-heart-pulse', '#EF4444'),
        ('Beauty', 1, 'fa-spa', '#EC4899'),
        ('Entertainment', 1, 'fa-film', '#A855F7'),
        ('Subscriptions', 1, 'fa-repeat', '#6366F1'),
        ('Education', 1, 'fa-graduation-cap', '#1D4ED8'),
        ('Clothing', 1, 'fa-shirt', '#D946EF'),
        ('Travel', 1, 'fa-plane', '#06B6D4'),
        ('Gifts', 1, 'fa-gift', '#F43F5E'),
        ('Donate', 1, 'fa-hand-holding-heart', '#BE123C'),
        ('Insurance', 1, 'fa-shield-halved', '#14B8A6'),
        ('Pets', 1, 'fa-paw', '#84CC16'),
        ('Other', 1, 'fa-ellipsis', '#78716C'),
        ('Salary', 2, 'fa-briefcase', '#10B981'),
        ('Freelance', 2, 'fa-laptop', '#3B82F6'),
        ('Interest', 2, 'fa-piggy-bank', '#CA8A04'),
        ('Cashback', 2, 'fa-coins', '#F59E0B'),
        ('Sales', 2, 'fa-tag', '#F97316'),
        ('Refunds', 2, 'fa-rotate-left', '#0EA5E9'),
        ('Gifts', 2, 'fa-gift', '#F43F5E'),
        ('Other income', 2, 'fa-ellipsis', '#78716C')
),
styled AS (
    UPDATE "Categories" AS c
    SET "Icon" = d.icon, "Color" = d.color
    FROM defaults AS d
    WHERE c."Name" = d.name::citext
      AND c."Type" = d.type
      AND c."CreatedBy" = 'System'
      AND NOT c."IsDeleted"
      AND c."Icon" IS NULL
      AND c."Color" IS NULL
    RETURNING c."Id"
)
INSERT INTO "Categories" ("Name", "Type", "MonthlyLimit", "Icon", "Color", "CreatedAt", "CreatedBy", "IsDeleted")
SELECT d.name::citext, d.type, 0, d.icon, d.color, now(), 'System', false
FROM defaults AS d
WHERE NOT EXISTS (
    SELECT 1
    FROM "Categories" AS c
    WHERE c."Name" = d.name::citext
      AND c."Type" = d.type
      AND NOT c."IsDeleted");

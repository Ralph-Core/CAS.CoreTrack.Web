-- CORE AGILE SYSTEM: System Configuration menu rows.
-- Idempotent. Safe to re-run. Depends on 001_template_tables.sql.
--
-- The sidebar is a projection of system_menus, so this row is what makes the
-- page reachable from the navigation. The route itself is always reachable at
-- /system-configuration even with no row here.

INSERT INTO system_menus (user_access_type_id, menu_name, menu_path, menu_icon, parent_id, is_parent, is_sub_parent, order_by)
SELECT t.id, 'System Configuration', '/system-configuration', 'settings', NULL, 0, 0, 900
FROM user_access_types t
WHERE t.access_type = 'Administrator'
  AND NOT EXISTS (
      SELECT 1 FROM system_menus m
      WHERE m.menu_path = '/system-configuration' AND m.user_access_type_id = t.id);

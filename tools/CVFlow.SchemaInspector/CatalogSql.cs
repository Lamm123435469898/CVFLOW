namespace CVFlow.SchemaInspector;

internal static class CatalogSql
{
    // Approval is intentionally not a caller-controlled argument or environment flag.
    // Changing this requires separately approved source review of Q1-I execution.
    internal static bool InheritanceSupplementApproved => false;

    // BeginTransactionAsync sets REPEATABLE READ; no catalog query precedes this.
    internal const string ReadOnly = "SET TRANSACTION READ ONLY;";
    internal const string StatementTimeout = "SET LOCAL statement_timeout = '5s';";
    internal const string LockTimeout = "SET LOCAL lock_timeout = '1s';";
    internal const string IdleTimeout = "SET LOCAL idle_in_transaction_session_timeout = '30s';";
    internal const string Rollback = "ROLLBACK;";

    internal const string Q0 = """
        SELECT pg_catalog.current_database() AS database_name,
               session_user AS inspection_login,
               current_user AS inspection_effective_role,
               pg_catalog.current_setting('server_version_num') AS server_version_num,
               pg_catalog.current_setting('transaction_read_only') AS transaction_read_only,
               pg_catalog.current_setting('transaction_isolation') AS transaction_isolation,
               pg_catalog.current_setting('search_path') AS inspection_search_path,
               pg_catalog.current_schema() AS inspection_current_schema,
               pg_catalog.current_setting('session_replication_role') AS replication_role;
        """;

    internal const string Q1 = """
        SELECT n.oid AS schema_oid, n.nspname AS schema_name,
               c.oid AS relation_oid, c.relname AS relation_name,
               c.relkind, c.relpersistence,
               c.relrowsecurity AS row_security_enabled,
               c.relforcerowsecurity AS row_security_forced,
               c.relhasrules AS has_rewrite_rules,
               c.relispartition AS is_partition,
               pg_catalog.pg_get_userbyid(c.relowner) AS relation_owner,
               pg_catalog.pg_table_is_visible(c.oid) AS visible_in_inspection_search_path
        FROM pg_catalog.pg_namespace AS n
        JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
        WHERE n.nspname = $1 AND c.relname = 'jobs';
        """;

    internal const string Q1I = """
        SELECT c.oid AS relation_oid,
               EXISTS (SELECT 1 FROM pg_catalog.pg_inherits AS i
                       WHERE i.inhrelid = c.oid) AS has_parent_relation,
               EXISTS (SELECT 1 FROM pg_catalog.pg_inherits AS i
                       WHERE i.inhparent = c.oid) AS has_child_relation
        FROM pg_catalog.pg_namespace AS n
        JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
        WHERE n.nspname = $1 AND c.relname = 'jobs'
          AND c.oid = $2::pg_catalog.oid;
        """;

    internal const string Q2 = """
        SELECT wanted.column_name, c.oid AS relation_oid,
               a.attnum, (a.attnum IS NOT NULL) AS column_exists,
               tn.nspname AS type_schema, t.typname AS type_name,
               (a.atttypid = 'pg_catalog.uuid'::pg_catalog.regtype) AS exact_uuid_type,
               a.attnotnull AS not_null,
               a.atthasdef AS catalog_has_default,
               (ad.oid IS NOT NULL) AS default_or_generation_entry_present,
               a.attidentity AS identity_mode,
               a.attgenerated AS generated_mode,
               EXISTS (
                   SELECT 1 FROM pg_catalog.pg_constraint AS k
                   WHERE k.conrelid = c.oid AND k.contype = 'p'
                     AND k.conkey = ARRAY[a.attnum]
               ) AS single_column_primary_key
        FROM (VALUES ('id'), ('created_by')) AS wanted(column_name)
        CROSS JOIN pg_catalog.pg_namespace AS n
        JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
        LEFT JOIN pg_catalog.pg_attribute AS a
          ON a.attrelid = c.oid AND a.attname = wanted.column_name
         AND a.attnum > 0 AND NOT a.attisdropped
        LEFT JOIN pg_catalog.pg_type AS t ON t.oid = a.atttypid
        LEFT JOIN pg_catalog.pg_namespace AS tn ON tn.oid = t.typnamespace
        LEFT JOIN pg_catalog.pg_attrdef AS ad
          ON ad.adrelid = a.attrelid AND ad.adnum = a.attnum
        WHERE n.nspname = $1 AND c.relname = 'jobs'
        ORDER BY wanted.column_name;
        """;

    internal const string Q3 = """
        SELECT a.attname AS column_name, ad.oid AS definition_oid,
               pn.nspname AS referenced_function_schema,
               p.proname AS referenced_function_name,
               p.prosecdef AS security_definer,
               p.provolatile AS volatility
        FROM pg_catalog.pg_namespace AS n
        JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
        JOIN pg_catalog.pg_attribute AS a
          ON a.attrelid = c.oid AND a.attnum > 0 AND NOT a.attisdropped
        JOIN pg_catalog.pg_attrdef AS ad
          ON ad.adrelid = a.attrelid AND ad.adnum = a.attnum
        LEFT JOIN pg_catalog.pg_depend AS d
          ON d.classid = 'pg_catalog.pg_attrdef'::pg_catalog.regclass
         AND d.objid = ad.oid
         AND d.refclassid = 'pg_catalog.pg_proc'::pg_catalog.regclass
        LEFT JOIN pg_catalog.pg_proc AS p ON p.oid = d.refobjid
        LEFT JOIN pg_catalog.pg_namespace AS pn ON pn.oid = p.pronamespace
        WHERE n.nspname = $1 AND c.relname = 'jobs'
          AND a.attname IN ('id', 'created_by')
        ORDER BY a.attname, pn.nspname, p.proname;
        """;

    internal const string Q3IdDefaultIdentity = """
        SELECT c.oid AS relation_oid, a.attname AS column_name, ad.oid AS definition_oid,
               (pg_catalog.pg_get_expr(ad.adbin, ad.adrelid) = 'gen_random_uuid()')
                   AS canonical_default_deparse_match,
               CASE
                   WHEN pg_catalog.pg_get_expr(ad.adbin, ad.adrelid) = 'gen_random_uuid()'
                    AND expected_fn.oid IS NOT NULL
                    AND expected_fn.prorettype = 'pg_catalog.uuid'::pg_catalog.regtype
                   THEN 'pg_catalog.gen_random_uuid'
                   ELSE 'OTHER_OR_UNRESOLVED'
               END AS default_function_identity,
               expected_fn.oid AS expected_function_oid,
               expected_ns.nspname AS expected_function_schema,
               expected_fn.proname AS expected_function_name,
               pg_catalog.format_type(expected_fn.prorettype, NULL) AS expected_return_type
        FROM pg_catalog.pg_namespace AS n
        JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
        JOIN pg_catalog.pg_attribute AS a
          ON a.attrelid = c.oid AND a.attnum > 0 AND NOT a.attisdropped
        LEFT JOIN pg_catalog.pg_attrdef AS ad
          ON ad.adrelid = a.attrelid AND ad.adnum = a.attnum
        LEFT JOIN pg_catalog.pg_proc AS expected_fn
          ON expected_fn.oid = pg_catalog.to_regprocedure('pg_catalog.gen_random_uuid()')::pg_catalog.oid
        LEFT JOIN pg_catalog.pg_namespace AS expected_ns ON expected_ns.oid = expected_fn.pronamespace
        WHERE n.nspname = $1 AND c.relname = 'jobs' AND a.attname = 'id';
        """;

    internal const string Q4 = """
        SELECT tr.oid AS trigger_oid, tr.tgname AS trigger_name,
               tr.tgenabled AS enabled_mode, tr.tgisinternal AS internal_trigger,
               ((tr.tgtype::integer & 1) <> 0) AS row_trigger,
               ((tr.tgtype::integer & 2) <> 0) AS before_trigger,
               ((tr.tgtype::integer & 64) <> 0) AS instead_of_trigger,
               ((tr.tgtype::integer & 4) <> 0) AS fires_on_insert,
               ((tr.tgtype::integer & 16) <> 0) AS fires_on_update,
               tr.tgattr::text AS update_column_numbers,
               (tr.tgqual IS NOT NULL) AS has_when_condition,
               pn.nspname AS function_schema, p.proname AS function_name,
               p.prosecdef AS security_definer,
               tr.tgdeferrable, tr.tginitdeferred
        FROM pg_catalog.pg_namespace AS n
        JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
        JOIN pg_catalog.pg_trigger AS tr ON tr.tgrelid = c.oid
        JOIN pg_catalog.pg_proc AS p ON p.oid = tr.tgfoid
        JOIN pg_catalog.pg_namespace AS pn ON pn.oid = p.pronamespace
        WHERE n.nspname = $1 AND c.relname = 'jobs'
          AND ((tr.tgtype::integer & 4) <> 0 OR (tr.tgtype::integer & 16) <> 0)
        ORDER BY tr.tgname;
        """;

    internal const string Q4ConstraintDetails = """
        SELECT tr.oid AS trigger_oid, tr.tgname AS trigger_name,
               tr.tgenabled AS enabled_mode, tr.tgisinternal AS internal_trigger,
               tr.tgconstraint AS constraint_oid,
               con.conname AS constraint_name, con.contype AS constraint_type,
               con.convalidated AS constraint_validated,
               con.condeferrable AS constraint_deferrable,
               con.condeferred AS constraint_initially_deferred,
               con.confupdtype AS foreign_key_update_action,
               con.confdeltype AS foreign_key_delete_action,
               con.confmatchtype AS foreign_key_match_type,
               referencing_ns.nspname AS referencing_schema,
               referencing_table.relname AS referencing_relation,
               referenced_ns.nspname AS referenced_schema,
               referenced_table.relname AS referenced_relation,
               pn.nspname AS function_schema, p.proname AS function_name,
               p.prosecdef AS security_definer
        FROM pg_catalog.pg_namespace AS jobs_ns
        JOIN pg_catalog.pg_class AS jobs ON jobs.relnamespace = jobs_ns.oid
        JOIN pg_catalog.pg_trigger AS tr ON tr.tgrelid = jobs.oid
        LEFT JOIN pg_catalog.pg_constraint AS con ON con.oid = tr.tgconstraint
        LEFT JOIN pg_catalog.pg_class AS referencing_table ON referencing_table.oid = con.conrelid
        LEFT JOIN pg_catalog.pg_namespace AS referencing_ns ON referencing_ns.oid = referencing_table.relnamespace
        LEFT JOIN pg_catalog.pg_class AS referenced_table ON referenced_table.oid = con.confrelid
        LEFT JOIN pg_catalog.pg_namespace AS referenced_ns ON referenced_ns.oid = referenced_table.relnamespace
        JOIN pg_catalog.pg_proc AS p ON p.oid = tr.tgfoid
        JOIN pg_catalog.pg_namespace AS pn ON pn.oid = p.pronamespace
        WHERE jobs_ns.nspname = $1 AND jobs.relname = 'jobs'
          AND ((tr.tgtype::integer & 4) <> 0 OR (tr.tgtype::integer & 16) <> 0)
        ORDER BY tr.oid;
        """;

    internal const string Q5Role = """
        SELECT r.oid AS application_role_oid, r.rolname AS application_role,
               r.rolcanlogin AS can_login, r.rolinherit AS inherits_privileges
        FROM pg_catalog.pg_roles AS r
        WHERE r.rolname = $1;
        """;

    internal const string Q5Privileges = """
        SELECT r.rolname AS application_role, n.nspname AS schema_name,
               c.oid AS relation_oid, a.attname AS column_name,
               requested.privilege,
               pg_catalog.has_database_privilege(
                   r.oid, pg_catalog.current_database(), 'CONNECT') AS database_connect,
               pg_catalog.has_schema_privilege(r.oid, n.oid, 'USAGE') AS schema_usage,
               pg_catalog.has_column_privilege(
                   r.oid, c.oid, a.attnum, requested.privilege) AS effective_column_privilege
        FROM pg_catalog.pg_roles AS r
        CROSS JOIN pg_catalog.pg_namespace AS n
        JOIN pg_catalog.pg_class AS c ON c.relnamespace = n.oid
        JOIN pg_catalog.pg_attribute AS a
          ON a.attrelid = c.oid AND a.attnum > 0 AND NOT a.attisdropped
        CROSS JOIN (VALUES ('SELECT'), ('INSERT'), ('UPDATE')) AS requested(privilege)
        WHERE r.rolname = $2 AND n.nspname = $1 AND c.relname = 'jobs'
          AND a.attname IN ('id', 'created_by')
        ORDER BY a.attname, requested.privilege;
        """;
}

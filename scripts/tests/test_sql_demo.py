# Role: Tests SQL launcher isolation and the prepared schema offline.
import importlib.util,unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
def module(name):
    spec=importlib.util.spec_from_file_location(name,ROOT/'scripts'/f'{name}.py');m=importlib.util.module_from_spec(spec);spec.loader.exec_module(m);return m

class SqlDemoTests(unittest.TestCase):
    def test_sql_launcher_removes_sample_identity_and_requires_all_connections(self):
        launcher=module('run-sql-api')
        with self.assertRaises(ValueError): launcher.settings({})
        env=launcher.settings({k:'test-only' for k in ('NBJEWEL_SQL_CONNECTION','NBJEWEL_IDENTITY_CONNECTION','AI_PLATFORM_CONNECTION')}|{'SampleIdentity__Enabled':'true','SampleIdentity__StaffPassword':'not-a-real-password','ASPNETCORE_URLS':'http://0.0.0.0:99'})
        self.assertEqual('Sql',env['Repository__Provider']);self.assertEqual('false',env['SampleIdentity__Enabled'])
        self.assertNotIn('SampleIdentity__StaffPassword',env);self.assertEqual('http://localhost:5155',env['ASPNETCORE_URLS'])
    def test_prepared_schema_is_additive_and_transactional(self):
        sql=module('prepare-sql-demo').prepare()
        self.assertIn('ROLLBACK TRANSACTION',sql);self.assertNotIn('DROP TABLE',sql);self.assertNotIn('DELETE FROM',sql)
        for table in ['dbo.ItemImageAsset','dbo.AspNetUsers','dbo.CustomerPortals','dbo.AiPublicationProducts']: self.assertIn(table,sql)

if __name__=='__main__':unittest.main()

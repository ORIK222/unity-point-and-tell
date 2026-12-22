using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace PointAndTell.Tests
{
    public sealed class ReportTests
    {
        const string Temp = "Temp/PointAndTellTests";
        GameObject barrel, lid;
        string folder;

        [SetUp]
        public void Open()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
            barrel = new GameObject("Barrel");
            barrel.AddComponent<TestBarrel>();
            lid = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            lid.name = "Lid";
            lid.transform.parent = barrel.transform;
            folder = Notes.Use(Temp);
        }

        [TearDown]
        public void Close()
        {
            Notes.Clear();
            Notes.Use(folder);
            Directory.Delete(Temp,true);
        }

        [Test]
        public void PicksTheParentThatHasTheScript()
        {
            // Installed from a link the test barrel belongs to a foreign package, whose scripts do not count.
            bool own = ObjectReport.IsOwn(barrel.GetComponent<TestBarrel>());
            Assert.That(ObjectReport.Subject(lid),Is.SameAs(own ? barrel : lid));
            var alone = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Assert.That(ObjectReport.Subject(alone),Is.SameAs(alone));
        }

        [Test]
        public void DoesNotTakeTheWholeLevelForOneObject()
        {
            for (int i = 0; i < 70; i++) GameObject.CreatePrimitive(PrimitiveType.Cube).transform.parent = barrel.transform;
            Assert.That(ObjectReport.Subject(lid),Is.SameAs(lid));
        }

        [Test]
        public void NamesTheFileAndTheLiveValues()
        {
            var data = new SerializedObject(barrel.GetComponent<TestBarrel>());
            data.FindProperty("force").floatValue = 12.5f;
            data.ApplyModifiedPropertiesWithoutUndo();
            string text = ObjectReport.Write(barrel,new ObjectPicker.Hit { Target = lid });
            Assert.That(text,Does.Contain("Object: Barrel"));
            Assert.That(text,Does.Contain("Clicked part: Barrel/Lid"));
            Assert.That(text,Does.Contain("TestBarrel in Packages/com.pointandtell.unity/Tests/Objects/TestBarrel.cs"));
            Assert.That(text,Does.Contain("force: 12.5"));
            Assert.That(text,Does.Contain("push: (0, 2.5, 0)"));
            Assert.That(text,Does.Contain("health = 37"));
        }

        [Test]
        public void KeepsSecretsOut()
        {
            string text = ObjectReport.Write(barrel,new ObjectPicker.Hit { Target = lid });
            Assert.That(text,Does.Contain("apiKey: (hidden)"));
            Assert.That(text,Does.Not.Contain("abc123"));
        }

        /// Ids of every part of a nested prefab and of a variant, compared with what Unity itself says.
        [Test]
        public void FindsThePrefabByTheIdOfTheObject()
        {
            const string Folder = "Assets/PointAndTellTemp";
            AssetDatabase.CreateFolder("Assets","PointAndTellTemp");
            try
            {
                string door = Folder+"/Door.prefab", house = Folder+"/House.prefab", red = Folder+"/Red House.prefab", scene = Folder+"/Street.unity";
                PrefabUtility.SaveAsPrefabAsset(barrel,door);
                var building = new GameObject("House");
                ((GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(door))).transform.parent = building.transform;
                new GameObject("Roof").transform.parent = building.transform;
                PrefabUtility.SaveAsPrefabAsset(building,house);
                var variant = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(house));
                PrefabUtility.SaveAsPrefabAsset(variant,red);

                var street = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                foreach (string path in new[] { house,red }) PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                new GameObject("Alone");
                EditorSceneManager.SaveScene(street,scene);
                foreach (var root in street.GetRootGameObjects())
                foreach (var part in root.GetComponentsInChildren<Transform>())
                {
                    var id = GlobalObjectId.GetGlobalObjectIdSlow(part.gameObject);
                    var chain = PrefabFinder.Find(scene,id.targetPrefabId^id.targetObjectId);
                    var expected = root.name == "Alone" ? new string[0] : part.name == "Barrel" || part.name == "Lid" || part.name == "Door" ? new[] { house,door } : new[] { house };
                    if (root.name == "Red House") expected = expected.Prepend(red).ToArray();
                    Assert.That(chain,Is.EqualTo(expected),root.name+"/"+part.name);
                }
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
                AssetDatabase.DeleteAsset(Folder);
            }
        }

        [Test]
        public void NotesOutliveAReloadAndCanBeCleared()
        {
            var first = Notes.Add(" explodes too weakly ","Object: Barrel\nScript: X",new byte[] { 1 });
            Notes.Add("","Object: Lamp",null);
            Notes.Use(Temp);
            string text = Notes.Text();
            Assert.That(text,Does.Contain("1. explodes too weakly"));
            Assert.That(text,Does.Contain("   Object: Barrel"));
            Assert.That(text,Does.Contain(first.Picture));
            Assert.That(text,Does.Contain("2. (no comment"));
            Assert.That(File.ReadAllText(Temp+"/notes.md"),Is.EqualTo(text),"agents read the same text from the file");
            Assert.That(File.Exists(first.Picture));
            Notes.Clear();
            Assert.That(File.Exists(first.Picture),Is.False);
            Assert.That(Notes.All,Is.Empty);
            Assert.That(File.Exists(Temp+"/notes.md"),Is.False);
        }

        [Test]
        public void TheAgentTicksWhatItHasDone()
        {
            Notes.Add("first","Object: A",null);
            Notes.Add("second","Object: B",null);
            Notes.Add("third","Object: C",null);
            string file = Temp+"/notes.md";
            File.WriteAllText(file,File.ReadAllText(file).Replace("- [ ] 2. second","- [x] 2. second"));
            File.SetLastWriteTimeUtc(file,System.DateTime.UtcNow.AddSeconds(5));
            Assert.That(Notes.All.Select(n => n.Done),Is.EqualTo(new[] { false,true,false }));
            Assert.That(Notes.Open,Is.EqualTo(2));
            Assert.That(Notes.Text(),Does.Contain("1. first").And.Contain("3. third").And.Not.Contain("second"),"what is done is not sent again");

            Notes.Add("fourth","Object: D",null);
            Assert.That(File.ReadAllText(file),Does.Contain("- [x] 2. second").And.Contain("- [ ] 4. fourth"));
            Notes.Use(Temp);
            Assert.That(Notes.All[1].Done,"outlives a reload");
            Notes.Tick(Notes.All[1],false);
            Assert.That(Notes.Text(),Does.Contain("- [ ] 2. second"),"still wrong, so it goes to the agent again");
        }

        [UnityTest]
        public IEnumerator TheListShowsWhatToCheck()
        {
            if (Application.isBatchMode) Assert.Ignore("There are no windows in batch mode.");
            var picture = new Texture2D(64,36);
            Notes.Add("first","Object: A",picture.EncodeToPNG(),"A",false,null,new Vector2(.9f,.1f));
            Notes.Tick(Notes.Add("second","Object: B",null),true);
            Object.DestroyImmediate(picture);
            var window = ScriptableObject.CreateInstance<NotesWindow>();
            try
            {
                window.Show();
                yield return null;
                var ticks = window.rootVisualElement.Query<Toggle>().ToList();
                Assert.That(ticks.Select(t => t.value),Is.EqualTo(new[] { false,true }));
                ticks[0].value = true;
                Assert.That(Notes.Open,Is.Zero);
            }
            finally
            {
                window.Close();
            }
        }

        [Test]
        public void DeletingOneNoteLeavesTheOthersAlone()
        {
            string strip = Notes.Keep(new byte[] { 2 },"_before.jpg");
            var first = Notes.Add("first","Object: A",new byte[] { 1 },"A",false,strip);
            var second = Notes.Add("second","Object: B",new byte[] { 1 },"B",true,strip);
            Assert.That(first.Picture,Is.Not.EqualTo(second.Picture),"also in the same millisecond");
            Notes.Delete(first);
            Assert.That(File.Exists(first.Picture),Is.False);
            Assert.That(File.Exists(strip),"the other note still needs it");
            Assert.That(Notes.Text(),Does.Contain("2. second").And.Contain("the place is circled").And.Contain(strip));
            Assert.That(Notes.Add("third","Object: C",null).Number,Is.EqualTo(3));
            Notes.Edit(second," second, but louder ");
            Assert.That(Notes.Text(),Does.Contain("2. second, but louder"));
            Notes.Clear();
            Assert.That(File.Exists(strip),Is.False);
        }

        [Test]
        public void ReadsTheNotesOfTheFirstVersion()
        {
            Directory.CreateDirectory(Temp);
            File.WriteAllText(Temp+"/notes.json","{\"Items\":[{\"Comment\":\"a\",\"Report\":\"Object: A\",\"Picture\":\"\"},{\"Comment\":\"b\",\"Report\":\"Object: B\",\"Picture\":\"\"}]}");
            Notes.Use(Temp);
            Assert.That(Notes.All.Select(n => n.Number),Is.EqualTo(new[] { 1,2 }));
            Assert.That(Notes.Text(),Does.Contain("- [ ] 2. b"));
        }

        [Test]
        public void RemembersErrorsWithTheirPlace()
        {
            ErrorLog.Forget();
            const string stack = "UnityEngine.Debug:LogError (object)\nGun:Fire () (at Assets/Scripts/Gun.cs:42)\nGun:Update () (at Assets/Scripts/Gun.cs:12)";
            ErrorLog.Hear("just talking",stack,LogType.Log);
            ErrorLog.Hear("No bullet\nmore words",stack,LogType.Error);
            ErrorLog.Hear("No bullet",stack,LogType.Error);
            ErrorLog.Hear("NullReferenceException: gone","",LogType.Exception);
            string text = ObjectReport.Write(barrel,new ObjectPicker.Hit { Target = lid });
            ErrorLog.Forget();
            Assert.That(text,Does.Contain("No bullet (at Assets/Scripts/Gun.cs:42), 2 times, the last 0 s before"));
            Assert.That(text,Does.Contain("NullReferenceException: gone, 0 s before"));
            Assert.That(text,Does.Not.Contain("just talking"));
        }

#if POINT_INPUT_SYSTEM && ENABLE_INPUT_SYSTEM
        [TestCase(KeyCode.Tab,UnityEngine.InputSystem.Key.Tab)]
        [TestCase(KeyCode.F8,UnityEngine.InputSystem.Key.F8)]
        [TestCase(KeyCode.P,UnityEngine.InputSystem.Key.P)]
        [TestCase(KeyCode.Alpha1,UnityEngine.InputSystem.Key.Digit1)]
        [TestCase(KeyCode.Keypad5,UnityEngine.InputSystem.Key.Numpad5)]
        [TestCase(KeyCode.BackQuote,UnityEngine.InputSystem.Key.Backquote)]
        [TestCase(KeyCode.None,UnityEngine.InputSystem.Key.None)]
        public void UnderstandsTheShortcutKey(KeyCode code, UnityEngine.InputSystem.Key key) => Assert.That(GameWatcher.Translate(code),Is.EqualTo(key));
#endif
    }
}

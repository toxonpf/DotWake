"""Hiragana display and exact Japanese command reading comparisons."""
import pathlib
import sys
import unittest
sys.path.insert(0,str(pathlib.Path(__file__).resolve().parents[1]/"src"/"runtime"))
from dotwake import japanese_reading, matches, katakana_to_hiragana

class TestJapaneseReading(unittest.TestCase):
    def test_dictionary_and_kana(self):
        self.assertEqual(japanese_reading("日本語を話します"),"にほんごをはなします")
        self.assertEqual(japanese_reading("音声 認識"),"おんせいにんしき")
        self.assertEqual(katakana_to_hiragana("ﾄﾞｯﾄ マイク"),"どっと まいく")
    def test_exact_reading(self):
        self.assertTrue(matches("ドット マイク を ミュート","どっとまいくをみゅーと"))
        self.assertFalse(matches("ドット マイク を オン","どっとまいくをみゅーと"))
        self.assertFalse(matches("ドット マイク を ミュート して","どっとまいくをみゅーと"))
        self.assertFalse(matches("ねえ [unk] ドット","ねえどっと"))
    def test_unknown_marker(self):
        self.assertEqual(japanese_reading("ねえ [unk] ドット"),"ねえ［ふめい］どっと")
        self.assertIsNone(japanese_reading("[unk]",strict=True))
    def test_other_languages_unchanged(self):
        self.assertTrue(matches("Hey Dot","hey dot"))
        self.assertTrue(matches("Привет Дот","привет дот"))

if __name__=="__main__":unittest.main()

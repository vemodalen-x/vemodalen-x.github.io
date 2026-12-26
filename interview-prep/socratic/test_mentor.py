"""No GPU, progress, network or personal profiles needed for these regressions."""
import runpy
import importlib.util
import sys
import unittest
from pathlib import Path

original = sys.stdout
try:
    bridge = runpy.run_path(str(Path(__file__).with_name("mentor.py")))
    feedback = bridge["feedback_fields"]
finally:
    sys.stdout = original


class FeedbackTests(unittest.TestCase):
    @unittest.skipUnless(importlib.util.find_spec("deeptutor"), "requires local DeepTutor")
    def test_initial_review_intervals(self):
        for status, helped, expected in [
            ("correct", False, 72), ("correct", True, 24), ("partial", True, 12),
            ("incorrect", True, 4), ("ungraded", True, 0),
        ]:
            with self.subTest(status=status, helped=helped):
                result = dict(result=status, final=status!="ungraded")
                hours, _ = bridge["plan"](dict(panel=[], helped=helped), result)
                self.assertEqual(hours, expected)

    def setUp(self):
        self.payload = dict(current="如何验证抽样偏差？", story="我会分层抽检高置信样本，再按流量加权。",
                            panel=[dict(question="哪些样本可能漏检？")])
        self.data = dict(correction="未提及高置信样本", follow="如何验证抽样偏差 ?",
                         exercise="用两个分层构造反例，比较直接平均和加权结果。")

    def test_pass_cannot_invent_a_missing_point_or_repeat(self):
        advice = feedback(self.payload, "correct", self.data)
        self.assertNotIn("未提及", advice["correction"])
        self.assertIn(self.data["exercise"], advice["follow"])

    def test_explicit_acceptance_conflict_reopens_a_pass(self):
        guard = bridge["acceptance_conflict"]
        case = dict(topic="需求访谈", panel=[], story="下一轮不设具体量化门槛。")
        review = guard(case, "correct")
        self.assertEqual((review["status"], review["hours"]), ("ungraded", 0))
        self.assertIsNone(guard(case, "partial"))
        self.assertIsNone(guard(dict(case, topic="缓存有效性"), "correct"))
        for answer in ("不能取消验收标准。", "我反对‘不设门槛’。", "我撤回不设门槛的说法。", "我会先定基线，再与业务约定目标。"):
            self.assertIsNone(guard(dict(case, story=answer), "correct"))

    def test_proposed_design_keeps_the_technical_correction(self):
        self.data["correction"]="未明确区分已有做法与拟议设计，且未说明如何回查。"
        self.payload["story"]="这是拟议设计。超时后换键重试。"
        review=feedback(self.payload, "ungraded", self.data)
        self.assertEqual(review["correction"], "按拟议方案讨论。未说明如何回查。")
        self.payload["story"]="我已经发布了这个功能。"
        self.assertEqual(feedback(self.payload,"ungraded",self.data)["correction"], self.data["correction"])

    def test_pass_quotes_only_the_current_answer(self):
        self.data.update(correction="「分层抽检高置信样本」", follow="如果流量变化呢？")
        advice = feedback(self.payload, "correct", self.data)
        self.assertIn("分层抽检高置信样本", advice["correction"])
        self.assertEqual(self.data["follow"], advice["follow"])

    def test_keep_real_corrections_and_legacy_lessons(self):
        self.data.update(follow="哪些样本可能漏检?")
        for grade in ("incorrect", "partial", "ungraded"):
            advice = feedback(self.payload, grade, self.data)
            self.assertEqual(self.data["correction"], advice["correction"])
            self.assertNotEqual(self.data["follow"], advice["follow"])
        self.assertEqual(self.data, feedback({}, "correct", self.data))

    def test_transfer_exercise_is_not_just_the_answer(self):
        self.payload["story"] = "隔离环境固定模型与渲染，只切换配置，对同批帧重复回放，记录空掩码率、异常边缘比例和延迟，同时比对人工标注坏帧。"
        self.data["exercise"] = "在隔离环境中，固定模型和渲染，仅切换配置，对同一批帧重复回放，记录空掩码率、异常边缘比例和延迟，并比对人工标注坏帧。"
        self.assertIn("反例", feedback(self.payload, "correct", self.data)["exercise"])
        self.assertEqual(self.data["exercise"], feedback(self.payload, "partial", self.data)["exercise"])

    def test_bad_advice_stays_unscored(self):
        with self.assertRaises(ValueError):
            feedback(self.payload, "correct", dict(self.data, follow=" "))


if __name__ == "__main__":
    unittest.main()

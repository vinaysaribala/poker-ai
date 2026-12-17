import subprocess
import tempfile
import unittest
from pathlib import Path

from tools.check_docs import _repository_files, check_markdown


class CheckMarkdownTests(unittest.TestCase):
    def test_existing_and_missing_local_links(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "present.md").write_text("# Present\n", encoding="utf-8")
            source = root / "source.md"
            source.write_text(
                "[good](present.md#section)\n[missing](missing.md)\n"
                "[web](https://example.com)\n[anchor](#section)\n",
                encoding="utf-8",
            )
            errors = check_markdown(source, root)
            self.assertEqual(len(errors), 1)
            self.assertIn("missing.md", errors[0])

    def test_fenced_code_is_not_interpreted_as_links(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / "source.md"
            source.write_text("```md\n[example](missing.md)\n```\n", encoding="utf-8")
            self.assertEqual(check_markdown(source, root), [])

    def test_unclosed_fence_fails(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / "source.md"
            source.write_text("```text\nexample\n", encoding="utf-8")
            self.assertIn("unclosed code fence", check_markdown(source, root)[0])

    def test_fence_with_trailing_text_does_not_close(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / "source.md"
            source.write_text("```\n```text\n[example](missing.md)\n```\n", encoding="utf-8")
            self.assertEqual(check_markdown(source, root), [])

    def test_multiple_inline_code_spans_do_not_hide_real_links(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "present.md").write_text("# Present\n", encoding="utf-8")
            source = root / "source.md"
            source.write_text(
                "[good](present.md) `[example](absent-one.md)` "
                "``[example](absent-two.md)`` `first span` `second span` "
                "[missing](absent-real.md)\n",
                encoding="utf-8",
            )
            errors = check_markdown(source, root)
            self.assertEqual(len(errors), 1)
            self.assertIn("absent-real.md", errors[0])

    def test_longer_backtick_delimiters_can_contain_shorter_runs(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "present.md").write_text("# Present\n", encoding="utf-8")
            source = root / "source.md"
            source.write_text(
                "``literal ` tick and [example](absent.md)`` [good](present.md)\n",
                encoding="utf-8",
            )
            self.assertEqual(check_markdown(source, root), [])

    def test_escaped_backtick_does_not_start_code_span(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / "source.md"
            source.write_text(r"\`[real](missing.md)" + "\n", encoding="utf-8")
            errors = check_markdown(source, root)
            self.assertEqual(len(errors), 1)
            self.assertIn("missing.md", errors[0])

    def test_parent_reference_within_repository_is_valid(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            (root / "docs").mkdir()
            (root / "README.md").write_text("# Root\n", encoding="utf-8")
            (root / "docs" / "guide.md").write_text(
                "[root](../README.md) [sibling](sibling.md)\n",
                encoding="utf-8",
            )
            (root / "docs" / "sibling.md").write_text("# Sibling\n", encoding="utf-8")
            files = {
                Path("README.md"),
                Path("docs/guide.md"),
                Path("docs/sibling.md"),
            }
            self.assertEqual(
                check_markdown(root / "docs" / "guide.md", root, files),
                [],
            )

    def test_path_cannot_escape_repository_even_if_host_target_exists(self):
        with tempfile.TemporaryDirectory() as directory:
            parent = Path(directory)
            root = parent / "checkout-name"
            root.mkdir()
            outside_checkout = parent / "poker-ai"
            outside_checkout.mkdir()
            (outside_checkout / "README.md").write_text("# Other checkout\n", encoding="utf-8")
            source = root / "README.md"
            source.write_text("[host-dependent](../poker-ai/README.md)\n", encoding="utf-8")
            errors = check_markdown(source, root, {Path("README.md")})
            self.assertEqual(len(errors), 1)
            self.assertIn("escapes repository", errors[0])

    def test_host_file_missing_from_repository_inventory_is_rejected(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / "source.md"
            source.write_text("[ignored](ignored.md)\n", encoding="utf-8")
            (root / "ignored.md").write_text("# Host-only file\n", encoding="utf-8")
            self.assertIn(
                "missing repository link target",
                check_markdown(source, root, {Path("source.md")})[0],
            )

    def test_inventory_includes_untracked_but_excludes_ignored_files(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            subprocess.run(["git", "init", "-q"], cwd=root, check=True)
            (root / "tracked.md").write_text("# Tracked\n", encoding="utf-8")
            (root / "untracked.md").write_text("# Untracked\n", encoding="utf-8")
            (root / "ignored.md").write_text("# Ignored\n", encoding="utf-8")
            (root / ".gitignore").write_text("ignored.md\n", encoding="utf-8")
            subprocess.run(["git", "add", "tracked.md", ".gitignore"], cwd=root, check=True)

            files = _repository_files(root)

            self.assertIn(Path("tracked.md"), files)
            self.assertIn(Path("untracked.md"), files)
            self.assertNotIn(Path("ignored.md"), files)

    def test_unstaged_asset_deletion_is_reported(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            subprocess.run(["git", "init", "-q"], cwd=root, check=True)
            (root / "README.md").write_text("[logo](logo.png)\n", encoding="utf-8")
            (root / "logo.png").write_bytes(b"image")
            subprocess.run(
                ["git", "add", "README.md", "logo.png"],
                cwd=root,
                check=True,
            )

            (root / "logo.png").unlink()
            files = _repository_files(root)

            self.assertIn(Path("logo.png"), files)
            errors = check_markdown(root / "README.md", root, files)
            self.assertEqual(len(errors), 1)
            self.assertIn("missing repository link target", errors[0])
            self.assertIn("logo.png", errors[0])

    def test_staged_asset_deletion_is_reported(self):
        with tempfile.TemporaryDirectory() as directory:
            root = Path(directory)
            subprocess.run(["git", "init", "-q"], cwd=root, check=True)
            (root / "README.md").write_text("[logo](logo.png)\n", encoding="utf-8")
            (root / "logo.png").write_bytes(b"image")
            subprocess.run(
                ["git", "add", "README.md", "logo.png"],
                cwd=root,
                check=True,
            )

            (root / "logo.png").unlink()
            subprocess.run(
                ["git", "add", "-u", "--", "logo.png"],
                cwd=root,
                check=True,
            )
            files = _repository_files(root)

            self.assertNotIn(Path("logo.png"), files)
            errors = check_markdown(root / "README.md", root, files)
            self.assertEqual(len(errors), 1)
            self.assertIn("missing repository link target", errors[0])
            self.assertIn("logo.png", errors[0])


if __name__ == "__main__":
    unittest.main()

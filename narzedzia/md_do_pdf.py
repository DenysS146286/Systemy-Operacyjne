"""Dokument projektowy: Markdown -> HTML (potem LibreOffice robi z niego PDF).
Uzycie: python md_do_pdf.py docs/dokument_projektowy.md docs/dokument_projektowy.html
        soffice --headless --convert-to pdf:writer_web_pdf_Export docs/dokument_projektowy.html --outdir docs"""
import sys
import markdown

md = open(sys.argv[1], encoding="utf-8").read()
body = markdown.markdown(md, extensions=["tables", "fenced_code"])
body = body.replace("<table>", '<table border="1" cellspacing="0" cellpadding="2">')
css = """<style>
body{font-family:Calibri,Arial;font-size:9.5pt;line-height:1.2}
h1{font-size:15pt;margin:0 0 4pt} h2{font-size:12pt;margin:8pt 0 3pt} h3{font-size:10.5pt;margin:6pt 0 2pt}
table{border-collapse:collapse;font-size:8.5pt;margin:3pt 0} td,th{padding:1pt 3pt}
pre,code{font-family:Consolas;font-size:8pt} p{margin:2pt 0} ul,ol{margin:2pt 0}
</style>"""
open(sys.argv[2], "w", encoding="utf-8").write(
    '<html><head><meta charset="utf-8">' + css + "</head><body>" + body + "</body></html>")
